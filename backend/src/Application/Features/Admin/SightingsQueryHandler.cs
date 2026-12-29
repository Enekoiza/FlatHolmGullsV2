namespace Application.Features.Admin;

using Application.Abstractions;
using Application.Common;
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
        var (page, pageSize, boundedSkip) = Pagination.Clamp(request.Page, request.PageSize, MaxPageSize);

        var sightings = this.dbContext.Spotlogs.AsNoTracking();
        if (request.UserId is not null)
        {
            sightings = sightings.Where(s => s.UserId == request.UserId);
        }

        var totalCount = await sightings.CountAsync(cancellationToken);

        // An out-of-range page (boundedSkip at or past the last row) always yields an empty
        // page — skip straight to that rather than paying for the join/order/skip/take below,
        // which the database would otherwise have to fully sort just to return nothing. The
        // echoed page is the caller's own (clamped only to >= 1), not adjusted to the real last
        // page — an empty result already tells the caller they're past the end; silently
        // substituting a different page number would make it look like page N had zero rows,
        // which isn't true once N is actually within range.
        if (boundedSkip >= totalCount)
        {
            return new SightingsPageDto([], totalCount, page, pageSize);
        }

        // A single server-side left join replaces what used to be: load every spotlog into
        // memory, then two follow-up queries with an IN(...) list built from every distinct
        // ring/email seen — which at tens of thousands of sightings meant tens of thousands of
        // bound parameters per request. IX_Spotlog_Ts supports the ordered page directly. The
        // short-circuit above assumes this join never fans a spotlog row out to more than one
        // result row — true today since MetalRing is Bird's primary key and Address is unique on
        // EmailContact, both many-to-one — otherwise totalCount (a plain Spotlogs.Count) would
        // undercount the joined result and the short-circuit could skip a page the query itself
        // would have filled.
        var rows = await (
            from s in sightings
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
