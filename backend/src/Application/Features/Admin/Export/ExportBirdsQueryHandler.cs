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
        "Latitude", "Longitude", "Age", "Alive", "Colouringcode", "ColourRIngPosition", "Email",
    ];

    private readonly IApplicationDbContext dbContext;

    public ExportBirdsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<ExportData> Handle(ExportBirdsQuery request, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.SpecifyKind(request.Since.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        var metalRings = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && s.Ts >= cutoff)
            .Select(s => s.MetalRing!)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (metalRings.Count == 0)
        {
            return new(Headers, []);
        }

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => metalRings.Contains(b.MetalRing))
            .ToListAsync(cancellationToken);
        var birdByRing = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && metalRings.Contains(s.MetalRing))
            .ToListAsync(cancellationToken);
        var spotsByRing = spotlogs
            .GroupBy(s => s.MetalRing!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.OrderBy(s => s.Ts).ToList(), StringComparer.OrdinalIgnoreCase);

        var rows = new List<IReadOnlyList<string>>();

        foreach (var metalRing in metalRings.OrderBy(r => r, StringComparer.OrdinalIgnoreCase))
        {
            birdByRing.TryGetValue(metalRing, out var bird);

            var specie = bird?.Specie;
            var sex = bird?.Sex;
            var colourCode = bird?.ColourRingCode;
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
                    Text(colourPosition),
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
                        Text(colourPosition),
                        Text(spot.Email),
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
