namespace Application.Features.Admin.Export;

using System.Globalization;
using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class ExportBirdsQueryHandler : IRequestHandler<ExportBirdsQuery, ExportData>
{
    private static readonly string[] Headers =
    [
        "Record type", "Metal ring", "Specie", "Sex", "Date", "Location",
        "Latitude", "Longitude", "Age", "Alive", "Colouringcode", "Colouringcolour",
        "ColourRIngPosition", "Email", "Notes",
    ];

    private readonly IApplicationDbContext dbContext;

    public ExportBirdsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<ExportData> Handle(ExportBirdsQuery request, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.SpecifyKind(request.Since.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        // A SQL subquery (translated from Contains over an IQueryable, not a materialized C#
        // list) instead of building a distinct-ring list client-side and sending it back as an
        // IN(...) with one bound parameter per ring — at tens of thousands of sightings that
        // list could exceed practical parameter limits.
        var relevantMetalRings = this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && s.Ts >= cutoff)
            .Select(s => s.MetalRing!)
            .Distinct();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => relevantMetalRings.Contains(b.MetalRing))
            .ToListAsync(cancellationToken);

        if (birds.Count == 0)
        {
            return new(Headers, []);
        }

        var birdByRing = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        // Every historical sighting of a qualifying bird, not just the ones inside the window —
        // once a ring has any activity since the cutoff, its full history is exported. Projected
        // to only the columns this export actually uses (SpotId/SubmissionTs/GridRef aren't
        // among them) rather than materializing full Spotlog entities, which at tens of
        // thousands of rows otherwise pulls several unused columns over the wire for nothing.
        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && relevantMetalRings.Contains(s.MetalRing))
            .Select(s => new
            {
                MetalRing = s.MetalRing!,
                s.Ts,
                s.PlaceName,
                s.Latitude,
                s.Longitude,
                s.Age,
                s.IsAlive,
                s.Email,
                s.Notes,
            })
            .ToListAsync(cancellationToken);
        var spotsByRing = spotlogs
            .GroupBy(s => s.MetalRing, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Ts).ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = new List<IReadOnlyList<string>>();

        foreach (var metalRing in birds.Select(b => b.MetalRing).OrderBy(r => r, StringComparer.OrdinalIgnoreCase))
        {
            birdByRing.TryGetValue(metalRing, out var bird);

            var specie = bird?.Specie;
            var sex = bird?.Sex;
            var colourCode = bird?.ColourRingCode;
            var colourColour = bird?.ColourRingColour;
            var colourPosition = bird?.ColourRingPosition;

            if (bird is not null)
            {
                rows.Add(
                [
                    "N",
                    metalRing,
                    Text(specie),
                    Text(sex),
                    Date(bird.Ts),
                    Text(bird.PlaceName),
                    Number(bird.Latitude),
                    Number(bird.Longitude),
                    Text(bird.Age),
                    Alive(bird.Alive),
                    Text(colourCode),
                    Text(colourColour),
                    Text(colourPosition),
                    string.Empty,
                    string.Empty,
                ]);
            }

            if (spotsByRing.TryGetValue(metalRing, out var spots))
            {
                foreach (var spot in spots)
                {
                    rows.Add(
                    [
                        "S",
                        metalRing,
                        Text(specie),
                        Text(sex),
                        Date(spot.Ts),
                        Text(spot.PlaceName),
                        Number(spot.Latitude),
                        Number(spot.Longitude),
                        Text(spot.Age),
                        Alive(spot.IsAlive),
                        Text(colourCode),
                        Text(colourColour),
                        Text(colourPosition),
                        Text(spot.Email),
                        Text(spot.Notes),
                    ]);
                }
            }
        }

        return new(Headers, rows);
    }

    private static string Text(string? value) => value ?? string.Empty;

    private static string Date(DateTime? value) => value?.ToBritishDate() ?? string.Empty;

    private static string Number(decimal? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Alive(bool value) => value ? "1" : "0";
}
