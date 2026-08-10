namespace Application.Features.Statistics;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class StatisticsQueryHandler : IRequestHandler<StatisticsQuery, StatisticsResponse>
{
    private const int TopCountryCount = 10;
    private const int OldestBirdCount = 10;

    private readonly IApplicationDbContext dbContext;

    public StatisticsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<StatisticsResponse> Handle(StatisticsQuery request, CancellationToken cancellationToken)
    {
        // EF Core's MySqlConnector provider can't translate a record's positional constructor
        // inside a GroupBy projection — project to an anonymous type first, then map to the
        // DTO in memory.
        //
        // ConvertZeroDateTime (Infrastructure.DependencyInjection) round-trips a legacy MySQL
        // "0000-00-00" datetime as DateTime.MinValue rather than throwing (see
        // Shared.Formatting.BritishCulture's IsZeroDateSentinel) — left in, it would group into
        // a spurious "year 1" bar.
        var yearCounts = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.Ts != DateTime.MinValue)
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
        // "Oldest gulls still flying" is ranked by confirmed lifespan — the span between ringing
        // and the most recent sighting — not by "years since ringing until today", which would
        // credit a bird with being alive right now even if its last confirmed sighting was years
        // ago. Also requires a non-blank colour ring code AND colour (the chart identifies birds
        // by colour ring only, never by metal ring): some legacy rows have ColourRingCode and/or
        // ColourRingColour set to "" rather than NULL, and a code without a colour isn't
        // identifiable as a colour ring at all — a plain `!= null` check let those through with
        // an incomplete label and a broken /bird/ link.
        // b.Ts != DateTime.MinValue excludes the ConvertZeroDateTime sentinel for a legacy
        // "0000-00-00" ringing date (see the comment on the sightingsByYear query above) — left
        // in, it reads as "ringed in year 1", giving that bird a multi-thousand-year lifespan
        // that would always top this chart.
        var candidates = await this.dbContext.Birds.AsNoTracking()
            .Where(b => b.Alive
                && b.Ts != null
                && b.Ts != DateTime.MinValue
                && b.ColourRingCode != null
                && b.ColourRingCode.Trim() != ""
                && b.ColourRingColour != null
                && b.ColourRingColour.Trim() != "")
            .Select(b => new { b.MetalRing, b.ColourRingCode, b.ColourRingColour, RingedDate = b.Ts!.Value })
            .ToListAsync(cancellationToken);

        // EF Core's MySqlConnector provider can't translate a record's positional constructor
        // inside a GroupBy projection (see the sightingsByYear query above) — project to an
        // anonymous type first, then map to a dictionary in memory.
        var lastSightings = await this.dbContext.Spotlogs.AsNoTracking()
            .GroupBy(s => s.MetalRing)
            .Select(g => new { MetalRing = g.Key, LastSeen = g.Max(s => s.Ts) })
            .ToListAsync(cancellationToken);
        var lastSeenByRing = lastSightings
            .Where(x => x.MetalRing != null)
            .ToDictionary(x => x.MetalRing!, x => x.LastSeen, StringComparer.OrdinalIgnoreCase);

        return candidates
            .Select(b => lastSeenByRing.TryGetValue(b.MetalRing, out var lastSeen)
                ? new { b.ColourRingCode, b.ColourRingColour, b.RingedDate, LastSeen = lastSeen }
                : null)
            // A bird with no spotlog entry at all has no confirmed sighting since ringing, so
            // there's nothing to measure a span against — it can't appear on this chart.
            .Where(x => x is not null)
            .Select(x => new
            {
                x!.ColourRingCode,
                x.ColourRingColour,
                x.RingedDate,
                Years = YearsBetween(x.RingedDate, x.LastSeen),
            })
            .OrderByDescending(x => x.Years)
            .Take(OldestBirdCount)
            .Select(x =>
            {
                var colourRingCode = x.ColourRingCode!.Trim();
                var colourRingColour = x.ColourRingColour!.Trim();
                var ring = $"{colourRingColour} {colourRingCode}";

                return new OldestBirdDto(ring, colourRingCode, colourRingColour, x.RingedDate.Year, x.Years);
            })
            .ToList();
    }

    private static int YearsBetween(DateTime earlier, DateTime later)
    {
        var years = later.Year - earlier.Year;
        if (later.Month < earlier.Month || (later.Month == earlier.Month && later.Day < earlier.Day))
        {
            years--;
        }

        return Math.Max(years, 0);
    }
}
