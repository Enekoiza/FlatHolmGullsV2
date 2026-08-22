namespace Application.Features.Admin.Import;

using System.Globalization;
using Application.Abstractions;
using Application.Common;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using ColourRingCode = Shared.Formatting.ColourRingCode;

public sealed class ImportSpotlogsCommandHandler : IRequestHandler<ImportSpotlogsCommand, ImportSpotlogsResponse>
{
    private const int AgeMaxLength = 50;
    private const int EmailMaxLength = 255;
    private const int ObserverNameMaxLength = 255;

    // Well before any real ringing/sighting could exist, but excludes both a typo'd date (e.g.
    // a transposed "0200" for "2020") and the ConvertZeroDateTime sentinel — either would
    // corrupt the "most recent by Ts" ordering the reconciler and SubmitSighting rely on for
    // that ring going forward, exactly the failure UpdateSpotlogCommandValidator now also guards
    // against on the admin edit path.
    private static readonly DateTime MinimumValidDate = new(1900, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    // A historical import can plausibly have hundreds of distinct coordinates; geocoding is a
    // billed, ~150-300ms HTTP call per unique point (deduplicated below), so this bounds a
    // single import request to roughly a minute of geocoding rather than risking a multi-minute
    // call chain that a client/proxy times out mid-import. Rows past the cap simply import with
    // no PlaceName — LookupBirdQueryHandler's lazy backfill fills it in the next time someone
    // views that bird publicly.
    private const int MaxGeocodingCallsPerImport = 200;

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

        // Precomputed once so ResolveBird is an O(1) lookup per row instead of an O(birds) scan
        // per row (which made a large import — thousands of rows against thousands of birds —
        // dominated by CPU-bound string comparisons rather than I/O). Keys are upper-invariant
        // on both sides (here and in ResolveBird) so the dictionary's default (ordinal) equality
        // reproduces the case-insensitive match the per-row scan used to do directly. Grouped by
        // the bird's own (code, colour) pair with the tie-break already applied per group,
        // matching the original per-row OrderByDescending(Ts).ThenByDescending(MetalRing).First().
        var birdsByCodeAndColour = allBirds
            .Where(b => b.ColourRingCode is not null && b.ColourRingColour is not null)
            .GroupBy(b => (Code: b.ColourRingCode!.ToUpperInvariant(), Colour: b.ColourRingColour!.ToUpperInvariant()))
            .ToDictionary(
                g => g.Key,
                g => g.OrderByDescending(b => b.Ts).ThenByDescending(b => b.MetalRing).First());

        // A cheap, purely in-memory first pass over the same columns the main loop below reads,
        // just to resolve which birds this file could possibly touch — so the query right after
        // it can fetch existing (MetalRing, Ts) pairs scoped to only those rings, the same way
        // SpotlogAliveReconciler scopes its own queries to a touched-rings set, rather than
        // loading every sighting ever recorded for the whole scheme.
        var possiblyTouchedRings = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in data.Rows)
        {
            var code = Value(row.Values, colourRingCodeIndex).Trim();
            var colour = Value(row.Values, ringColourIndex).Trim();
            if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(colour))
            {
                continue;
            }

            var resolved = ResolveBird(birdsByCodeAndColour, code, colour);
            if (resolved is not null)
            {
                possiblyTouchedRings.Add(resolved.MetalRing);
            }
        }

        // (MetalRing, Ts, Latitude, Longitude) is what a re-sighting means for import-duplicate
        // purposes: the same bird reported at the same place on the same date. Coordinates are
        // included (not just ring+date) so two genuinely distinct same-day re-sightings of one
        // bird at different locations — routine for an active colour-ringing scheme — aren't
        // flagged as duplicates of each other. Without this check at all, an admin re-running an
        // import after a partial failure, or a source file that itself contains the same
        // historical sighting twice (a common copy-paste artifact in hand-maintained ringing
        // spreadsheets), would silently double that sighting rather than being told about it.
        //
        // MetalRing is upper-invariant on both sides of the comparison: this query runs under
        // MySQL's case-insensitive (_ci) collation and can return a legacy spotlog row whose
        // stored casing differs from birdbto's (see RingCasingTests) — comparing that against
        // `bird.MetalRing` (the birdbto casing) with plain ordinal equality would silently fail
        // to recognize it as the same ring and let the duplicate back in.
        var existingSightingKeys = possiblyTouchedRings.Count == 0
            ? []
            : (await this.dbContext.Spotlogs.AsNoTracking()
                    .Where(s => possiblyTouchedRings.Contains(s.MetalRing!))
                    .Select(s => new { s.MetalRing, s.Ts, s.Latitude, s.Longitude })
                    .ToListAsync(cancellationToken))
                .Select(s => (s.MetalRing!.ToUpperInvariant(), s.Ts, s.Latitude, s.Longitude))
                .ToHashSet();

        var seenInFile = new HashSet<(string MetalRing, DateTime Ts, decimal Latitude, decimal Longitude)>();

        var errors = new List<ImportRowError>();
        var toAdd = new List<Spotlog>();
        var observerNames = new List<(string Email, string Name)>();
        var submissionTs = this.clock.UtcNow;

        // A historical import commonly has many rows sharing the exact same reported coordinate
        // (a fixed observation point, or coordinates copied down a spreadsheet column) — geocoding
        // is a billed, ~150-300ms HTTP call per unique point, and a large import that geocoded
        // every row individually could take minutes and risk a client/proxy timeout.
        var placeNameByCoordinate = new Dictionary<(decimal Latitude, decimal Longitude), string?>();
        var geocodingCallsRemaining = MaxGeocodingCallsPerImport;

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

            var bird = ResolveBird(birdsByCodeAndColour, colourRingCode, ringColour);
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

            if (ts.Value < MinimumValidDate || ts.Value > this.clock.UtcNow.AddDays(1))
            {
                errors.Add(new ImportRowError(rowNumber, $"Sighting date '{rawTs}' is out of the valid range."));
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

            // Checked only once every other field on the row has already validated — a row that's
            // also invalid for some other reason should be reported for that, not masked behind a
            // duplicate message. See the comment above existingSightingKeys for what this key means.
            var sightingKey = (bird.MetalRing.ToUpperInvariant(), ts.Value, latitude.Value, longitude.Value);
            if (existingSightingKeys.Contains(sightingKey) || !seenInFile.Add(sightingKey))
            {
                errors.Add(new ImportRowError(
                    rowNumber,
                    $"A sighting for '{ringColour} {colourRingCode}' on {ts.Value:yyyy-MM-dd} already exists or is duplicated in this file."));
                continue;
            }

            var age = ageIndex is null ? null : NullIfBlank(Value(values, ageIndex));
            if (age is not null && age.Length > AgeMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Age '{age}' is longer than {AgeMaxLength} characters; it was left blank."));
                age = null;
            }

            var coordinate = (latitude.Value, longitude.Value);
            if (!placeNameByCoordinate.TryGetValue(coordinate, out var placeName))
            {
                if (geocodingCallsRemaining > 0)
                {
                    geocodingCallsRemaining--;
                    placeName = await this.geocoder.GetPlaceNameAsync(latitude.Value, longitude.Value, cancellationToken);
                }

                placeNameByCoordinate[coordinate] = placeName;
            }

            var email = emailIndex is null ? null : NullIfBlank(Value(values, emailIndex));
            if (email is not null && email.Length > EmailMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Email '{email}' is longer than {EmailMaxLength} characters; it was left blank."));
                email = null;
            }

            var observerName = observerNameIndex is null ? null : NullIfBlank(Value(values, observerNameIndex));
            if (observerName is not null && observerName.Length > ObserverNameMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Observer name is longer than {ObserverNameMaxLength} characters; it was left blank."));
                observerName = null;
            }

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

            var touchedRings = toAdd.Select(s => s.MetalRing!).ToList();
            await SpotlogAliveReconciler.ReconcileAsync(this.dbContext, touchedRings, cancellationToken);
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
        // existing pairing" rule extended across the rows of one file. OrdinalIgnoreCase because
        // EmailContacts.Address is matched case-insensitively everywhere else in this file (the
        // column's _ci collation) — a plain Dictionary/Contains would otherwise treat
        // "Foo@x.com" and "foo@x.com" as distinct, letting the second one's insert trip the
        // unique index and, via the catch below, detach and lose the whole batch's pairings.
        var firstNameByEmail = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (email, name) in observerNames)
        {
            firstNameByEmail.TryAdd(email, name);
        }

        var candidateEmails = firstNameByEmail.Keys.ToList();
        var alreadyPaired = await this.dbContext.EmailContacts.AsNoTracking()
            .Where(e => candidateEmails.Contains(e.Address!))
            .Select(e => e.Address!)
            .ToHashSetAsync(StringComparer.OrdinalIgnoreCase, cancellationToken);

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

    private static BirdBto? ResolveBird(
        IReadOnlyDictionary<(string Code, string Colour), BirdBto> birdsByCodeAndColour,
        string colourRingCode,
        string ringColour)
    {
        var (withPrefix, withoutPrefix) = ColourRingCode.Variants(colourRingCode);
        var colourUpper = ringColour.ToUpperInvariant();

        // A code can plausibly resolve under both its prefixed and unprefixed form (unlikely in
        // practice, but the original per-row scan didn't rule it out either) — collect both
        // dictionary hits (at most 2) and apply the exact same OrderByDescending tie-break the
        // precomputation above and the original per-row scan both used, rather than hand-rolling
        // nullable comparisons that could disagree with LINQ's null-sorts-first semantics.
        var candidates = new List<BirdBto>(2);
        if (birdsByCodeAndColour.TryGetValue((withPrefix.ToUpperInvariant(), colourUpper), out var withPrefixBird))
        {
            candidates.Add(withPrefixBird);
        }

        if (birdsByCodeAndColour.TryGetValue((withoutPrefix.ToUpperInvariant(), colourUpper), out var withoutPrefixBird))
        {
            candidates.Add(withoutPrefixBird);
        }

        return candidates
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
