namespace Application.Features.Admin.Import;

using System.Globalization;
using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class ImportBirdsCommandHandler : IRequestHandler<ImportBirdsCommand, ImportBirdsResponse>
{
    private const string Sex = "U";
    private const string Place = "FLH";
    private const decimal Longitude = -3.120979m;
    private const decimal Latitude = 51.377602m;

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
            ?? throw new InvalidOperationException("The metal ring column must be mapped.");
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

        for (var r = 0; r < data.Rows.Count; r++)
        {
            var row = data.Rows[r];
            var rowNumber = r + 2;

            var metalRing = Value(row, metalRingIndex).Trim();
            if (string.IsNullOrWhiteSpace(metalRing))
            {
                errors.Add(new ImportRowError(rowNumber, "The metal ring is blank."));
                skipped++;
                continue;
            }

            if (existingRings.Contains(metalRing) || !seen.Add(metalRing))
            {
                errors.Add(new ImportRowError(rowNumber, $"Metal ring '{metalRing}' already exists or is duplicated in this file."));
                skipped++;
                continue;
            }

            var rawDate = Value(row, dateIndex);
            var parsedDate = ParseDate(rawDate);
            if (dateIndex is not null && !string.IsNullOrWhiteSpace(rawDate) && parsedDate is null)
            {
                errors.Add(new ImportRowError(rowNumber, $"Could not parse date '{rawDate}'; the ringing date was left blank."));
            }

            var bird = new BirdBto
            {
                MetalRing = metalRing,
                Sex = Sex,
                Alive = true,
                PlaceName = Place,
                Longitude = Longitude,
                Latitude = Latitude,
                Ts = parsedDate,
                Age = ageIndex is null ? null : NullIfBlank(AgeDefiner.GetAge(Value(row, ageIndex))),
                Specie = speciesIndex is null ? null : NullIfBlank(SpeciesDefiner.GetSpecies(Value(row, speciesIndex))),
            };

            ApplyColourRing(bird, Value(row, leftIndex), Value(row, rightIndex));

            toAdd.Add(bird);
        }

        if (toAdd.Count > 0)
        {
            this.dbContext.Birds.AddRange(toAdd);
            await this.dbContext.SaveChangesAsync(cancellationToken);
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

        if (DateTime.TryParseExact(value, DateFormats, CultureInfo.InvariantCulture, DateTimeStyles.None, out var exact))
        {
            return DateTime.SpecifyKind(exact, DateTimeKind.Utc);
        }

        if (DateTime.TryParse(value, CultureInfo.GetCultureInfo("en-GB"), DateTimeStyles.None, out var parsed))
        {
            return DateTime.SpecifyKind(parsed, DateTimeKind.Utc);
        }

        return null;
    }
}
