namespace Application.Features.Admin.Import;

using System.Globalization;
using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class ImportBirdsCommandHandler : IRequestHandler<ImportBirdsCommand, ImportBirdsResponse>
{
    private const string Sex = "U";
    private const string Place = "FLH";
    private const decimal Longitude = -3.120979m;
    private const decimal Latitude = 51.377602m;

    // Mirrors the varchar column widths in BirdBtoConfiguration — checked here so a single
    // over-length cell produces a per-row error instead of a DbUpdateException that aborts the
    // whole batch (which, before this validation, discarded every other row's successful
    // import along with it).
    private const int MetalRingMaxLength = 20;
    private const int SpecieMaxLength = 50;
    private const int AgeMaxLength = 50;
    private const int ColourRingCodeMaxLength = 20;
    private const int ColourRingColourMaxLength = 20;

    // Common hand-written conventions for "this bird has no colour ring" across ringing
    // spreadsheets — none of these are a parse failure worth warning the admin about.
    private static readonly HashSet<string> NoRingSentinels = new(StringComparer.OrdinalIgnoreCase)
    {
        "-", "n/a", "na", "none", "no", "0", "unringed", "unknown", "?",
    };

    private static readonly string[] DateFormats =
    [
        "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd", "dd/MM/yyyy HH:mm", "yyyy-MM-dd HH:mm:ss",
    ];

    private readonly ISpreadsheetReader reader;
    private readonly IApplicationDbContext dbContext;

    public ImportBirdsCommandHandler(ISpreadsheetReader reader, IApplicationDbContext dbContext)
    {
        this.reader = reader;
        this.dbContext = dbContext;
    }

    public async Task<ImportBirdsResponse> Handle(ImportBirdsCommand request, CancellationToken cancellationToken)
    {
        var data = this.reader.Read(request.FileName, request.Content);

        var headerIndex = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < data.Headers.Count; i++)
        {
            headerIndex.TryAdd(data.Headers[i], i);
        }

        int? ColumnIndex(string fieldKey)
        {
            if (request.Mapping.TryGetValue(fieldKey, out var column)
                && !string.IsNullOrWhiteSpace(column)
                && headerIndex.TryGetValue(column, out var index))
            {
                return index;
            }

            return null;
        }

        var metalRingIndex = ColumnIndex(ImportFields.MetalRing)
            ?? throw new BadRequestException(ErrorCodes.BadRequest, "The metal ring column must be mapped.");
        var dateIndex = ColumnIndex(ImportFields.Date);
        var ageIndex = ColumnIndex(ImportFields.Age);
        var speciesIndex = ColumnIndex(ImportFields.Species);
        var leftIndex = ColumnIndex(ImportFields.LeftColourRing);
        var rightIndex = ColumnIndex(ImportFields.RightColourRing);

        var existingRings = (await this.dbContext.Birds
                .AsNoTracking()
                .Select(b => b.MetalRing)
                .ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var errors = new List<ImportRowError>();
        var toAdd = new List<BirdBto>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var skipped = 0;

        foreach (var row in data.Rows)
        {
            var rowNumber = row.SourceRow;
            var values = row.Values;

            // Every ring is stored upper-case (see Shared.Formatting.ColourRingCode.Normalize) —
            // this is the only path that creates a bird's MetalRing from raw spreadsheet input.
            var metalRing = Shared.Formatting.ColourRingCode.Normalize(Value(values, metalRingIndex))!;
            if (string.IsNullOrWhiteSpace(metalRing))
            {
                errors.Add(new ImportRowError(rowNumber, "The metal ring is blank."));
                skipped++;
                continue;
            }

            if (metalRing.Length > MetalRingMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Metal ring '{metalRing}' is longer than {MetalRingMaxLength} characters."));
                skipped++;
                continue;
            }

            if (existingRings.Contains(metalRing) || !seen.Add(metalRing))
            {
                errors.Add(new ImportRowError(rowNumber, $"Metal ring '{metalRing}' already exists or is duplicated in this file."));
                skipped++;
                continue;
            }

            var rawDate = Value(values, dateIndex);
            var parsedDate = ParseDate(rawDate);
            if (dateIndex is not null && !string.IsNullOrWhiteSpace(rawDate) && parsedDate is null)
            {
                errors.Add(new ImportRowError(rowNumber, $"Could not parse date '{rawDate}'; the ringing date was left blank."));
            }

            var age = ageIndex is null ? null : NullIfBlank(AgeDefiner.GetAge(Value(values, ageIndex)));
            if (age is not null && age.Length > AgeMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Age '{age}' is longer than {AgeMaxLength} characters; it was left blank."));
                age = null;
            }

            var specie = speciesIndex is null ? null : NullIfBlank(SpeciesDefiner.GetSpecies(Value(values, speciesIndex)));
            if (specie is not null && specie.Length > SpecieMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, $"Species '{specie}' is longer than {SpecieMaxLength} characters; it was left blank."));
                specie = null;
            }

            var bird = new BirdBto
            {
                MetalRing = metalRing,
                PublicId = Shared.Formatting.PublicId.Generate(),
                Sex = Sex,
                Alive = true,
                PlaceName = Place,
                Longitude = Longitude,
                Latitude = Latitude,
                Ts = parsedDate,
                Age = age,
                Specie = specie,
            };

            var leftValue = Value(values, leftIndex);
            var rightValue = Value(values, rightIndex);
            ApplyColourRing(bird, leftValue, rightValue);

            if (bird.ColourRingCode is null)
            {
                // A value was entered but didn't match a recognized colour-ring shape (a stray
                // note, a mis-split cell) — without this the bird imports silently with no colour
                // ring at all, and nothing tells the admin why a value they can see in the
                // spreadsheet didn't make it in. Checked independently per side (not "whichever
                // one is blank") so the warning names the actual offending cell, and skips
                // common hand-written "no ring" conventions (-, N/A, none, ...) that are
                // perfectly correct data, not a parse failure worth flagging.
                if (LooksLikeAttemptedRing(leftValue))
                {
                    errors.Add(new ImportRowError(
                        rowNumber, $"Colour ring value '{leftValue.Trim()}' isn't a recognized ring format; it was left blank."));
                }
                else if (LooksLikeAttemptedRing(rightValue))
                {
                    errors.Add(new ImportRowError(
                        rowNumber, $"Colour ring value '{rightValue.Trim()}' isn't a recognized ring format; it was left blank."));
                }
            }

            if (bird.ColourRingCode?.Length > ColourRingCodeMaxLength || bird.ColourRingColour?.Length > ColourRingColourMaxLength)
            {
                errors.Add(new ImportRowError(rowNumber, "The colour ring value is too long; it was left blank."));
                bird.ColourRingCode = null;
                bird.ColourRingColour = null;
                bird.ColourRingPosition = null;
            }

            toAdd.Add(bird);
        }

        if (toAdd.Count > 0)
        {
            this.dbContext.Birds.AddRange(toAdd);

            try
            {
                await this.dbContext.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // A row failed a database constraint (e.g. an over-length value that slipped
                // past the validation above) after passing every earlier check. Without this,
                // a single bad row aborts the whole batch with a bare 500 and no indication of
                // which row or why.
                throw new BadRequestException(
                    ErrorCodes.ImportFailed,
                    "One of the rows contains a value that is too long or otherwise invalid for its column. No rows were saved.");
            }
        }

        return new ImportBirdsResponse(toAdd.Count, skipped, errors);
    }

    private static void ApplyColourRing(BirdBto bird, string leftValue, string rightValue)
    {
        if (ColourRingParser.TryParse(leftValue, out var colour, out var code))
        {
            bird.ColourRingColour = colour;
            bird.ColourRingCode = code;
            bird.ColourRingPosition = "Left-below";
        }
        else if (ColourRingParser.TryParse(rightValue, out colour, out code))
        {
            bird.ColourRingColour = colour;
            bird.ColourRingCode = code;
            bird.ColourRingPosition = "Right-below";
        }
    }

    private static bool LooksLikeAttemptedRing(string value)
    {
        var trimmed = value.Trim();
        return trimmed.Length > 0 && !NoRingSentinels.Contains(trimmed);
    }

    private static string Value(IReadOnlyList<string> row, int? index) =>
        index is int i && i < row.Count ? row[i] : string.Empty;

    private static string? NullIfBlank(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static DateTime? ParseDate(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        // bird.Ts is only ever displayed as a date (ToBritishDate()), never with a time
        // component, and every other row in the table is stored at midnight. A spreadsheet
        // time is UK wall-clock, not UTC — stamping "27/06/2024 23:30" as UTC and later
        // converting back to UK local for display adds an hour during BST and can push the
        // date onto the next day. Truncating to the date removes the ambiguity entirely and
        // keeps newly imported rows consistent with the rest of the table.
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
}
