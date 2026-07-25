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
        IQueryable<BirdBto> birdsQuery = string.IsNullOrWhiteSpace(request.MetalRing)
            ? this.dbContext.Birds.Where(b => b.ColourRingCode == request.ColourRingCode)
            : this.dbContext.Birds.Where(b => b.MetalRing == request.MetalRing);

        // A colour ring can be reused on a later bird once the earlier one is retired/dead —
        // callers that only look at the first record (the frontend does) need the most recently
        // ringed bird first, not an arbitrary one.
        var birds = await birdsQuery.OrderByDescending(b => b.Ts).ToListAsync(cancellationToken);

        if (birds.Count == 0)
        {
            throw new NotFoundException(
                ErrorCodes.BirdNotFound,
                "We couldn't find a bird matching that search.");
        }

        var metalRings = birds.Select(b => b.MetalRing).ToList();

        var sightings = await this.dbContext.Spotlogs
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

    private async Task BackfillPlaceNamesAsync(
        List<BirdBto> birds,
        List<Spotlog> sightings,
        CancellationToken cancellationToken)
    {
        var changed = false;

        foreach (var sighting in sightings)
        {
            if (!NeedsPlaceName(sighting.PlaceName))
            {
                continue;
            }

            var placeName = await this.geocoder.GetPlaceNameAsync(
                sighting.Latitude, sighting.Longitude, cancellationToken);
            if (!string.IsNullOrWhiteSpace(placeName))
            {
                sighting.PlaceName = placeName;
                changed = true;
            }
        }

        foreach (var bird in birds)
        {
            if (!NeedsPlaceName(bird.PlaceName) || bird.Latitude is null || bird.Longitude is null)
            {
                continue;
            }

            var placeName = await this.geocoder.GetPlaceNameAsync(
                bird.Latitude.Value, bird.Longitude.Value, cancellationToken);
            if (!string.IsNullOrWhiteSpace(placeName))
            {
                bird.PlaceName = placeName;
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
        bird.MetalRing,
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
