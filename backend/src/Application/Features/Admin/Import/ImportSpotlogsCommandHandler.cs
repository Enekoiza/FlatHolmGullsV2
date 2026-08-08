namespace Application.Features.Admin.Import;

using System.Globalization;
using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using ColourRingCode = Shared.Formatting.ColourRingCode;

public sealed class ImportSpotlogsCommandHandler : IRequestHandler<ImportSpotlogsCommand, ImportSpotlogsResponse>
{
    private const int AgeMaxLength = 50;

    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm", "yyyy-MM-dd HH:mm:ss",
    ];

    private readonly ISpreadsheetReader reader;
    private readonly IApplicationDbContext dbContext;
    private readonly IReverseGeocoder geocoder;
    private readonly IDateTimeProvider clock;

    public ImportSpotlogsCommandHandler(
        ISpreadsheetReader reader, IApplicationDbContext dbContext, IReverseGeocoder geocoder, IDateTimeProvider clock)
    {
        this.reader = reader;
        this.dbContext = dbContext;
        this.geocoder = geocoder;
        this.clock = clock;
    }

    public async Task<ImportSpotlogsResponse> Handle(ImportSpotlogsCommand request, CancellationToken cancellationToken)
    {
        var data = this.reader.Read(request.FileName, request.Content);

        var headerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < data.Headers.Count; i++)
        {
            headerIndex.TryAdd(data.Headers[i], i);
        }

        int RequiredColumnIndex(string fieldKey, string label)
        {
            if (request.Mapping.TryGetValue(fieldKey, out var column)
                && !string.IsNullOrWhiteSpace(column)
                && headerIndex.TryGetValue(column, out var index))
            {
                return index;
            }

            throw new BadRequestException(ErrorCodes.BadRequest, $"The {label} column must be mapped.");
        }

        int? OptionalColumnIndex(string fieldKey)
        {
            if (request.Mapping.TryGetValue(fieldKey, out var column)
                && !string.IsNullOrWhiteSpace(column)
                && headerIndex.TryGetValue(column, out var index))
            {
                return index;
            }

            return null;
        }

        var colourRingCodeIndex = RequiredColumnIndex(SpotlogImportFields.ColourRingCode, "colour ring code");
        var ringColourIndex = RequiredColumnIndex(SpotlogImportFields.RingColour, "colour ring colour");
        var tsIndex = RequiredColumnIndex(SpotlogImportFields.Ts, "sighting date");
        var latitudeIndex = RequiredColumnIndex(SpotlogImportFields.Latitude, "latitude");
        var longitudeIndex = RequiredColumnIndex(SpotlogImportFields.Longitude, "longitude");
        var isAliveIndex = RequiredColumnIndex(SpotlogImportFields.IsAlive, "status");
        var emailIndex = OptionalColumnIndex(SpotlogImportFields.Email);
        var observerNameIndex = OptionalColumnIndex(SpotlogImportFields.ObserverName);
        var ageIndex = OptionalColumnIndex(SpotlogImportFields.Age);
        var notesIndex = OptionalColumnIndex(SpotlogImportFields.Notes);

        // Loaded once and matched in memory (rather than one query per row) — mirrors
        // ImportBirdsCommandHandler's existing-rings lookup; the birdbto table is small enough
        // for an admin bulk-import tool that this is cheaper than N round-trips.
        var allBirds = await this.dbContext.Birds.AsNoTracking().ToListAsync(cancellationToken);

        var errors = new List<ImportRowError>();
        var toAdd = new List<Spotlog>();
        var observerNames = new List<(string Email, string Name)>();
        var submissionTs = this.clock.UtcNow;

        foreach (var row in data.Rows)
        {
            var rowNumber = row.SourceRow;
            var values = row.Values;

            var colourRingCode = Value(values, colourRingCodeIndex).Trim();
            var ringColour = Value(values, ringColourIndex).Trim();
            if (string.IsNullOrWhiteSpace(colourRingCode) || string.IsNullOrWhiteSpace(ringColour))
            {
                errors.Add(new ImportRowError(rowNumber, "The colour ring code or colour is blank."));
                continue;
            }

            var bird = ResolveBird(allBirds, colourRingCode, ringColour);
            if (bird is null)
            {
                errors.Add(new ImportRowError(rowNumber, $"No gull found matching colour ring '{ringColour} {colourRingCode}'."));
                continue;
            }

            var rawTs = Value(values, tsIndex);
            var ts = ParseTs(rawTs);
            if (ts is null)
            {
                errors.Add(new ImportRowError(rowNumber, $"Could not parse sighting date '{rawTs}'."));
                continue;
            }

            var latitude = ParseDecimal(Value(values, latitudeIndex));
            if (latitude is null || latitude < -90m || latitude > 90m)
            {
                errors.Add(new ImportRowError(rowNumber, $"Latitude '{Value(values, latitudeIndex)}' is missing or out of range."));
                continue;
            }

            var longitude = ParseDecimal(Value(values, longitudeIndex));
            if (longitude is null || longitude < -180m || longitude > 180m)
            {
                errors.Add(new ImportRowError(rowNumber, $"Longitude '{Value(values, longitudeIndex)}' is missing or out of range."));
                continue;
            }

            var rawIsAlive = Value(values, isAliveIndex);
            var isAlive = ParseIsAlive(rawIsAlive);
            if (isAlive is null)
            {
                errors.Add(new ImportRowError(rowNumber, $"Could not parse status '{rawIsAlive}' as alive/dead."));
                continue;
            }

            var age = ageIndex is null ? null : NullIfBlank(Value(values, ageIndex));
            if (age is not null && age.Length > AgeMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Age '{age}' is longer than {AgeMaxLength} characters; it was left blank."));
                age = null;
            }

            var placeName = await this.geocoder.GetPlaceNameAsync(latitude.Value, longitude.Value, cancellationToken);

            var email = emailIndex is null ? null : NullIfBlank(Value(values, emailIndex));
            var observerName = observerNameIndex is null ? null : NullIfBlank(Value(values, observerNameIndex));
            if (email is not null && observerName is not null)
            {
                observerNames.Add((email, observerName));
            }

            toAdd.Add(new Spotlog
            {
                MetalRing = bird.MetalRing,
                Ts = ts.Value,
                SubmissionTs = submissionTs,
                Latitude = latitude.Value,
                Longitude = longitude.Value,
                IsAlive = isAlive.Value,
                Email = email,
                Age = age,
                Notes = notesIndex is null ? null : NullIfBlank(Value(values, notesIndex)),
                PlaceName = placeName,
            });
        }

        if (toAdd.Count > 0)
        {
            this.dbContext.Spotlogs.AddRange(toAdd);

            try
            {
                await this.dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                throw new BadRequestException(
                    ErrorCodes.ImportFailed,
                    "One of the rows contains a value that is invalid for its column. No rows were saved.");
            }

            await this.ReconcileAliveStatusAsync(toAdd, cancellationToken);
            await this.PairObserverNamesAsync(observerNames, cancellationToken);
        }

        return new ImportSpotlogsResponse(toAdd.Count, data.Rows.Count - toAdd.Count, errors);
    }

    /// <summary>
    /// Mirrors SubmitSightingCommandHandler.PairEmailWithNameAsync — a name is only ever
    /// attached to an email that doesn't already have one, never overwritten — but batched: an
    /// admin import processes many rows sequentially with no race between them, so there's no
    /// need for the single-submission path's per-row check-then-insert.
    /// </summary>
    private async Task PairObserverNamesAsync(IReadOnlyList<(string Email, string Name)> observerNames, CancellationToken cancellationToken)
    {
        if (observerNames.Count == 0)
        {
            return;
        }

        // First name seen per email wins, matching the single-submission "don't overwrite an
        // existing pairing" rule extended across the rows of one file.
        var firstNameByEmail = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (email, name) in observerNames)
        {
            firstNameByEmail.TryAdd(email, name);
        }

        var candidateEmails = firstNameByEmail.Keys.ToList();
        var alreadyPaired = await this.dbContext.EmailContacts.AsNoTracking()
            .Where(e => candidateEmails.Contains(e.Address!))
            .Select(e => e.Address!)
            .ToListAsync(cancellationToken);

        var toPair = firstNameByEmail
            .Where(kv => !alreadyPaired.Contains(kv.Key))
            .Select(kv => new EmailContact { Address = kv.Key, Name = kv.Value })
            .ToList();

        if (toPair.Count == 0)
        {
            return;
        }

        this.dbContext.EmailContacts.AddRange(toPair);

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent public submission paired one of these emails first, tripping the
            // unique index — the pairing exists either way, so this isn't an error. Detach the
            // Added entries so nothing re-attempts (and re-fails on) the same insert later.
            foreach (var entry in this.dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }
        }
    }

    /// <summary>
    /// After a batch of historical sightings is inserted, each affected bird's Alive flag must
    /// reflect whichever sighting (already on file, or just imported) has the latest Ts — mirrors
    /// the "most recent sighting wins" rule in SubmitSightingCommandHandler, but without its
    /// per-row row-lock: a bulk admin import is a single sequential operation, not a
    /// concurrency-sensitive public endpoint.
    /// </summary>
    private async Task ReconcileAliveStatusAsync(IReadOnlyList<Spotlog> imported, CancellationToken cancellationToken)
    {
        var touchedRings = imported.Select(s => s.MetalRing!).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var candidates = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => touchedRings.Contains(s.MetalRing!))
            .OrderByDescending(s => s.Ts)
            .ThenByDescending(s => s.SubmissionTs)
            .ThenByDescending(s => s.SpotId)
            .ToListAsync(cancellationToken);

        var latestByRing = candidates
            .GroupBy(s => s.MetalRing!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var birds = await this.dbContext.Birds
            .Where(b => touchedRings.Contains(b.MetalRing))
            .ToListAsync(cancellationToken);

        foreach (var bird in birds)
        {
            if (latestByRing.TryGetValue(bird.MetalRing, out var latest) && bird.Alive != latest.IsAlive)
            {
                bird.Alive = latest.IsAlive;
            }
        }

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }

    private static BirdBto? ResolveBird(IReadOnlyList<BirdBto> birds, string colourRingCode, string ringColour)
    {
        var (withPrefix, withoutPrefix) = ColourRingCode.Variants(colourRingCode);

        // This resolves against a pre-fetched in-memory list (see the comment above the caller),
        // so unlike SubmitSightingCommandHandler/LookupBirdQueryHandler — which run this same
        // match as SQL under the table's case-insensitive (_ci) collation — plain `==` here would
        // be C#'s case-sensitive comparison and silently fail to match a code that differs only
        // in case (e.g. an uploaded "f:931" against a stored "F:931").
        return birds
            .Where(b => (string.Equals(b.ColourRingCode, withPrefix, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(b.ColourRingCode, withoutPrefix, StringComparison.OrdinalIgnoreCase))
                && string.Equals(b.ColourRingColour, ringColour, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(b => b.Ts)
            .ThenByDescending(b => b.MetalRing)
            .FirstOrDefault();
    }

    private static string Value(IReadOnlyList<string> row, int? index) =>
        index is int i && i < row.Count ? row[i] : string.Empty;

    private static string? NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTime? ParseTs(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
        {
            return DateTime.SpecifyKind(exact.Date, DateTimeKind.Utc);
        }

        if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("en-GB"), DateTimeStyles.None, out var parsed))
        {
            return DateTime.SpecifyKind(parsed.Date, DateTimeKind.Utc);
        }

        return null;
    }

    private static decimal? ParseDecimal(string value) =>
        decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out var result) ? result : null;

    private static bool? ParseIsAlive(string value) =>
        value.Trim().ToLowerInvariant() switch
        {
            "true" or "1" or "yes" or "alive" or "y" => true,
            "false" or "0" or "no" or "dead" or "n" => false,
            _ => null,
        };
}
