namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class SightingsQueryHandler : IRequestHandler<SightingsQuery, SightingsPageDto>
{
    private const int MaxPageSize = 500;

    private readonly IApplicationDbContext dbContext;

    public SightingsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<SightingsPageDto> Handle(SightingsQuery request, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        // page has no upper bound (a deliberately out-of-range page must still return an empty
        // page, not an error), so (page - 1) * pageSize computed in int can overflow — e.g.
        // page=5,000,000 with pageSize=500 wraps to a negative number, which Skip() then rejects
        // with an ArgumentException (an unhandled 500) instead of the empty result an
        // out-of-range page should produce. Computed in long and clamped back into int's range;
        // any value that large is already far beyond real data and Skip(int.MaxValue) is exactly
        // as empty a result as the true (unrepresentable) skip count would have produced.
        var skip = (long)(page - 1) * pageSize;
        var boundedSkip = skip > int.MaxValue ? int.MaxValue : (int)skip;

        var totalCount = await this.dbContext.Spotlogs.CountAsync(cancellationToken);

        // A single server-side left join replaces what used to be: load every spotlog into
        // memory, then two follow-up queries with an IN(...) list built from every distinct
        // ring/email seen — which at tens of thousands of sightings meant tens of thousands of
        // bound parameters per request. IX_Spotlog_Ts supports the ordered page directly.
        var rows = await (
            from s in this.dbContext.Spotlogs.AsNoTracking()
            join b in this.dbContext.Birds.AsNoTracking() on s.MetalRing equals b.MetalRing into birds
            from b in birds.DefaultIfEmpty()
            join e in this.dbContext.EmailContacts.AsNoTracking() on s.Email equals e.Address into contacts
            from e in contacts.DefaultIfEmpty()
            orderby s.Ts descending, s.SpotId descending
            select new
            {
                s.SpotId,
                s.Ts,
                s.Latitude,
                s.Longitude,
                s.PlaceName,
                s.Email,
                s.MetalRing,
                s.Notes,
                BirdColour = b != null ? b.ColourRingColour : null,
                BirdCode = b != null ? b.ColourRingCode : null,
                Species = b != null ? b.Specie : null,
                Observer = e != null ? e.Name : null,
            })
            .Skip(boundedSkip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Building the display ring string is cheap once bounded to a single page — it was
        // only ever done client-side (after ToListAsync) because EF Core can't translate
        // string.Join into SQL, not because it needs the whole table.
        var items = rows.Select(r => new SightingRowDto(
                r.SpotId,
                ColourRingCode.DisplayRing(r.BirdColour, r.BirdCode, r.MetalRing),
                r.Species,
                r.Ts.ToBritishDate(),
                r.Ts.ToString("O"),
                r.Latitude,
                r.Longitude,
                r.PlaceName,
                r.Observer ?? r.Email,
                r.Email,
                r.MetalRing,
                r.BirdCode,
                r.Notes))
            .ToList();

        return new SightingsPageDto(items, totalCount, page, pageSize);
    }
}
