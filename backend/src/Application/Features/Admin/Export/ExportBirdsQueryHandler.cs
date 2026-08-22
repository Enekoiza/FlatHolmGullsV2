namespace Application.Features.Admin.Export;

using System.Globalization;
using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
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
    private readonly ExportOptions options;

    public ExportBirdsQueryHandler(IApplicationDbContext dbContext, ExportOptions options)
    {
        this.dbContext = dbContext;
        this.options = options;
    }

    public async Task<ExportData> Handle(ExportBirdsQuery request, CancellationToken cancellationToken)
    {
        var cutoff = BritishCulture.UkMidnightToUtc(request.Since);

        // A SQL subquery (translated from Contains over an IQueryable, not a materialized C#
        // list) instead of building a distinct-ring list client-side and sending it back as an
        // IN(...) with one bound parameter per ring — at tens of thousands of sightings that
        // list could exceed practical parameter limits.
        var relevantMetalRings = this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && s.Ts >= cutoff)
            .Select(s => s.MetalRing!)
            .Distinct();

        // spotlog.MetalRing has no foreign key to birdbto (a legacy table predating this app) —
        // a sighting can reference a ring with no matching bird row. Only rings that actually
        // resolve to a bird are exported (the row-emission loop below iterates `birds`, never
        // spotlogs directly), so the qualifying-ring set for both the row count and the
        // materialization below is narrowed to that intersection up front — otherwise the count
        // includes orphaned spotlogs the export was never going to write, and the cap can reject
        // an export smaller than it claims.
        var qualifyingRings = this.dbContext.Birds.AsNoTracking()
            .Where(b => relevantMetalRings.Contains(b.MetalRing))
            .Select(b => b.MetalRing);

        // This export is otherwise unbounded — however many birds/sightings the scheme has
        // logged — so, like ExportVisitorsQueryHandler, the row count (one row per bird plus one
        // per historical sighting of a qualifying bird) is checked before materializing anything.
        var birdCount = await this.dbContext.Birds.AsNoTracking()
            .Where(b => relevantMetalRings.Contains(b.MetalRing))
            .CountAsync(cancellationToken);
        var spotCount = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && qualifyingRings.Contains(s.MetalRing))
            .CountAsync(cancellationToken);

        var maxRows = request.Format == ExportFormat.Xlsx ? this.options.MaxBirdsXlsxRows : this.options.MaxBirdsCsvRows;
        var totalCount = birdCount + spotCount;
        if (totalCount > maxRows)
        {
            throw new BadRequestException(
                ErrorCodes.ExportTooLarge,
                $"This export would have {totalCount:N0} rows — too many for one request " +
                    $"(limit {maxRows:N0}). Narrow the 'since' date, or export directly from the database instead.");
        }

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
            .Where(s => s.MetalRing != null && qualifyingRings.Contains(s.MetalRing))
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
