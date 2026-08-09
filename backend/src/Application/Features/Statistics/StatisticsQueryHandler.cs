namespace Application.Features.Statistics;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class StatisticsQueryHandler : IRequestHandler<StatisticsQuery, StatisticsResponse>
{
    private const int TopCountryCount = 10;
    private const int OldestBirdCount = 10;

    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;

    public StatisticsQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.clock = clock;
    }

    public async Task<StatisticsResponse> Handle(StatisticsQuery request, CancellationToken cancellationToken)
    {
        // EF Core's MySqlConnector provider can't translate a record's positional constructor
        // inside a GroupBy projection — project to an anonymous type first, then map to the
        // DTO in memory.
        var yearCounts = await this.dbContext.Spotlogs.AsNoTracking()
            .GroupBy(s => s.Ts.Year)
            .Select(g => new { Year = g.Key, Count = g.Count() })
            .OrderBy(y => y.Year)
            .ToListAsync(cancellationToken);
        var sightingsByYear = yearCounts.Select(y => new YearCountDto(y.Year, y.Count)).ToList();

        var visitorCountries = await this.GetVisitorCountriesAsync(cancellationToken);
        var oldestLivingBirds = await this.GetOldestLivingBirdsAsync(cancellationToken);

        return new StatisticsResponse(sightingsByYear, visitorCountries, oldestLivingBirds);
    }

    private async Task<IReadOnlyList<CountryCountDto>> GetVisitorCountriesAsync(CancellationToken cancellationToken)
    {
        var rawCounts = await this.dbContext.Visitors.AsNoTracking()
            .Where(v => v.IsDataSubmitted && v.Country != null)
            .GroupBy(v => v.Country!)
            .Select(g => new { Country = g.Key, Count = g.Count() })
            .OrderByDescending(c => c.Count)
            .ToListAsync(cancellationToken);
        var counts = rawCounts.Select(c => new CountryCountDto(c.Country, c.Count)).ToList();

        if (counts.Count <= TopCountryCount)
        {
            return counts;
        }

        // Beyond the top 10, individual countries add noise without adding insight — folding the
        // long tail into a single bucket keeps the chart readable as more countries accumulate.
        var top = counts.Take(TopCountryCount).ToList();
        var otherTotal = counts.Skip(TopCountryCount).Sum(c => c.Visitors);
        top.Add(new CountryCountDto("Other", otherTotal));
        return top;
    }

    private async Task<IReadOnlyList<OldestBirdDto>> GetOldestLivingBirdsAsync(CancellationToken cancellationToken)
    {
        // "Oldest gulls still flying" means still being seen, not merely ringed a long time ago —
        // a bird ringed decades ago with no re-sighting since has no evidence it's still alive.
        // Also requires a non-blank colour ring code: the chart identifies birds by colour ring
        // only (never by metal ring), and some legacy rows have ColourRingCode set to "" rather
        // than NULL — a plain `!= null` check let those through with an empty label and a
        // broken /bird/ link.
        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => b.Alive
                && b.Ts != null
                && b.ColourRingCode != null
                && b.ColourRingCode.Trim() != ""
                && this.dbContext.Spotlogs.Any(s => s.MetalRing == b.MetalRing))
            .OrderBy(b => b.Ts)
            .Take(OldestBirdCount)
            .Select(b => new { b.ColourRingCode, b.ColourRingColour, b.Ts })
            .ToListAsync(cancellationToken);

        var now = this.clock.UtcNow;

        return birds
            .Select(b =>
            {
                var ringedDate = b.Ts!.Value;
                var years = now.Year - ringedDate.Year;
                if (now.Month < ringedDate.Month || (now.Month == ringedDate.Month && now.Day < ringedDate.Day))
                {
                    years--;
                }

                var colourRingCode = b.ColourRingCode!.Trim();
                var label = new[] { b.ColourRingColour, colourRingCode }
                    .Where(part => !string.IsNullOrWhiteSpace(part));
                var ring = string.Join(" ", label);

                return new OldestBirdDto(ring, colourRingCode, ringedDate.Year, Math.Max(years, 0));
            })
            .ToList();
    }
}
