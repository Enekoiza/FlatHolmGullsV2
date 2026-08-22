namespace Application.Features.Birds.Lookup;

using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class LookupBirdQueryHandler
    : IRequestHandler<LookupBirdQuery, BirdLookupResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IReverseGeocoder geocoder;

    public LookupBirdQueryHandler(IApplicationDbContext dbContext, IReverseGeocoder geocoder)
    {
        this.dbContext = dbContext;
        this.geocoder = geocoder;
    }

    public async Task<BirdLookupResponse> Handle(LookupBirdQuery request, CancellationToken cancellationToken)
    {
        List<BirdBto> birds;
        if (!string.IsNullOrWhiteSpace(request.PublicId))
        {
            birds = await this.dbContext.Birds.Where(b => b.PublicId == request.PublicId)
                .OrderByDescending(b => b.Ts).ToListAsync(cancellationToken);
        }
        else if (string.IsNullOrWhiteSpace(request.MetalRing))
        {
            // A colour ring can be reused on a later bird once the earlier one is retired/dead —
            // callers that only look at the first record (the frontend does) need the most
            // recently ringed bird first, not an arbitrary one.
            birds = await this.FindByColourRingAsync(request.ColourRingCode!, request.ColourRingColour, cancellationToken);
        }
        else
        {
            // MetalRing stays supported so a link shared before this bird had a colour ring (or
            // before PublicId existed at all) still resolves — the response never echoes it back
            // (see MapBird), and BirdRecordRoute redirects the browser to the bird's current
            // public-safe URL once it does.
            birds = await this.dbContext.Birds.Where(b => b.MetalRing == request.MetalRing)
                .OrderByDescending(b => b.Ts).ToListAsync(cancellationToken);
        }

        // The frontend can't always tell a metal ring apart from a colour ring code by shape
        // alone (a bare colour ring code, without the "F:" prefix, looks just like a metal
        // ring) — if a metal-ring search comes up empty, retry the same value as a colour ring
        // code before reporting not-found.
        if (birds.Count == 0 && !string.IsNullOrWhiteSpace(request.MetalRing))
        {
            birds = await this.FindByColourRingAsync(request.MetalRing, request.ColourRingColour, cancellationToken);
        }

        if (birds.Count == 0)
        {
            throw new NotFoundException(
                ErrorCodes.BirdNotFound,
                "We couldn't find a bird matching that search.");
        }

        var metalRings = birds.Select(b => b.MetalRing).ToList();

        // AsNoTracking: a well-photographed gull can have hundreds of sightings, and on this
        // public, anonymous, high-traffic endpoint the overwhelming majority already have a
        // PlaceName and are only ever read, never mutated. BackfillPlaceNamesAsync explicitly
        // attaches the handful (capped at MaxBackfillCallsPerRequest) that actually need it.
        var sightings = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && metalRings.Contains(s.MetalRing))
            .OrderByDescending(s => s.Ts)
            .ToListAsync(cancellationToken);

        await this.BackfillPlaceNamesAsync(birds, sightings, cancellationToken);

        var photos = await this.dbContext.Photos.AsNoTracking()
            .Where(p => p.MetalRing != null && metalRings.Contains(p.MetalRing))
            .ToListAsync(cancellationToken);

        var records = birds
            .Select(bird => new BirdRecord(
                MapBird(bird),
                sightings.Where(s => string.Equals(s.MetalRing, bird.MetalRing, StringComparison.OrdinalIgnoreCase))
                    .Select(MapSighting).ToList(),
                photos.Where(p => string.Equals(p.MetalRing, bird.MetalRing, StringComparison.OrdinalIgnoreCase))
                    .Select(MapPhoto).ToList()))
            .ToList();

        return new(records);
    }

    private Task<List<BirdBto>> FindByColourRingAsync(
        string colourRingCode, string? colourRingColour, CancellationToken cancellationToken)
    {
        var (withPrefix, withoutPrefix) = ColourRingCode.Variants(colourRingCode);
        // Secondary sort on MetalRing so a reused colour ring with tied/zero Ts values returns
        // birds in a stable, repeatable order (see SubmitSightingCommandHandler.ResolveBirdAsync
        // for the same fix — there it affects which bird a sighting attaches to, here it affects
        // display order, but both should be deterministic).
        return this.dbContext.Birds
            .Where(b => (b.ColourRingCode == withPrefix || b.ColourRingCode == withoutPrefix)
                // A colour ring code without a recorded colour isn't identifiable as a colour
                // ring — legacy rows can have this. It's still findable by metal ring (that
                // lookup doesn't go through this method), just not by colour ring search.
                && b.ColourRingColour != null
                && b.ColourRingColour.Trim() != ""
                // Optional disambiguator: a code alone can be reused across birds of different
                // colours (e.g. "Red 1ZF" and "Green 1ZF"). Callers that already know which
                // colour they mean (the statistics chart) pass it to pin the exact bird instead
                // of falling back to "most recently ringed", which isn't necessarily the same one.
                && (colourRingColour == null || b.ColourRingColour == colourRingColour))
            .OrderByDescending(b => b.Ts)
            .ThenByDescending(b => b.MetalRing)
            .ToListAsync(cancellationToken);
    }

    // A long-lived, well-photographed gull can have hundreds of backfill-needing sightings.
    // This is a public, unauthenticated GET — without a cap it can issue hundreds of sequential,
    // billed Google Geocoding calls (and hundreds of UPDATEs) from a single request.
    private const int MaxBackfillCallsPerRequest = 5;

    private const string UnknownPlaceholder = "Unknown location";

    private async Task BackfillPlaceNamesAsync(
        List<BirdBto> birds,
        List<Spotlog> sightings,
        CancellationToken cancellationToken)
    {
        var changed = false;
        var callsRemaining = MaxBackfillCallsPerRequest;
        // Many sightings of the same bird share (or nearly share) a coordinate — resolving each
        // one independently would repeat the same external call for no reason.
        var cache = new Dictionary<(decimal Lat, decimal Lon), string?>();

        async Task<string?> ResolveAsync(decimal latitude, decimal longitude)
        {
            var key = (latitude, longitude);
            if (cache.TryGetValue(key, out var cached))
            {
                return cached;
            }

            if (callsRemaining <= 0)
            {
                return null;
            }

            callsRemaining--;
            var placeName = await this.geocoder.GetPlaceNameAsync(latitude, longitude, cancellationToken);
            cache[key] = placeName;
            return placeName;
        }

        foreach (var sighting in sightings)
        {
            if (!NeedsPlaceName(sighting.PlaceName))
            {
                continue;
            }

            var placeName = await ResolveAsync(sighting.Latitude, sighting.Longitude);
            if (placeName is not null)
            {
                // sightings was fetched AsNoTracking (see the caller) — this is one of at most
                // MaxBackfillCallsPerRequest rows that actually needs writing back, so it's
                // attached individually rather than tracking the whole list up front.
                this.dbContext.Spotlogs.Attach(sighting);
                // GetPlaceNameAsync distinguishes these two outcomes deliberately (see
                // GoogleReverseGeocoder.ReadPlaceName): null means "ask again later" (a transient
                // failure, quota, config) and is never written here at all — `placeName is not
                // null` above already filtered it out, so NeedsPlaceName stays true and a future
                // lookup retries. An empty string means Google gave a definitive "nothing
                // nameable here" answer, which is permanent — stored as the sentinel below so it
                // never gets asked again.
                sighting.PlaceName = string.IsNullOrWhiteSpace(placeName) ? UnknownPlaceholder : placeName;
                changed = true;
            }
        }

        foreach (var bird in birds)
        {
            if (!NeedsPlaceName(bird.PlaceName) || bird.Latitude is null || bird.Longitude is null)
            {
                continue;
            }

            var placeName = await ResolveAsync(bird.Latitude.Value, bird.Longitude.Value);
            if (placeName is not null)
            {
                bird.PlaceName = string.IsNullOrWhiteSpace(placeName) ? UnknownPlaceholder : placeName;
                changed = true;
            }
        }

        if (changed)
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
    }

    // Recalculate when there is no place name, or when a previously stored value is a
    // Google "Plus Code" grid reference (which always contains a '+') rather than a real name.
    private static bool NeedsPlaceName(string? placeName)
        => string.IsNullOrWhiteSpace(placeName) || placeName.Contains('+');

    private static BirdDetailsDto MapBird(BirdBto bird) => new(
        bird.PublicId,
        bird.Specie,
        bird.Sex,
        bird.Alive,
        bird.Age,
        bird.ColourRingCode,
        bird.ColourRingColour,
        bird.ColourRingPosition,
        bird.Latitude,
        bird.Longitude,
        bird.GridRef,
        bird.PlaceName,
        bird.Ts,
        bird.Ts?.ToBritishDate());

    private static SightingDto MapSighting(Spotlog s) => new(
        s.SpotId,
        s.Ts,
        s.Ts.ToBritishDate(),
        s.SubmissionTs,
        s.Latitude,
        s.Longitude,
        s.IsAlive ? "Alive" : "Dead",
        s.PlaceName,
        s.GridRef,
        s.Age);

    private static PhotoDto MapPhoto(Photo p) => new(p.Id, p.PhotoName, $"/photos/{Uri.EscapeDataString(p.PhotoName)}", p.SpotId);
}
