namespace Application.Features.Admin.Photos;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class GalleryPhotosQueryHandler : IRequestHandler<GalleryPhotosQuery, GalleryPhotosResponse>
{
    private const int MaxPageSize = 500;

    private readonly IApplicationDbContext dbContext;

    public GalleryPhotosQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<GalleryPhotosResponse> Handle(GalleryPhotosQuery request, CancellationToken cancellationToken)
    {
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, MaxPageSize);

        // page has no upper bound (an out-of-range page must still return an empty page, not an
        // error) — see SightingsQueryHandler for why (page - 1) * pageSize needs long arithmetic
        // to avoid an int overflow that Skip() would otherwise reject with an unhandled 500.
        var skip = (long)(page - 1) * pageSize;
        var boundedSkip = skip > int.MaxValue ? int.MaxValue : (int)skip;

        var totalCount = await this.dbContext.Photos.CountAsync(cancellationToken);

        // A single server-side left join, ordered and paged in SQL — see SightingsQueryHandler
        // for why this replaces loading the whole `photo` table into memory and following up
        // with IN(...) lookups: photo can hold more rows than spotlog (up to
        // PhotoUploadOptions.MaxFileCount per sighting), so that pattern doesn't scale here
        // either. photo.MetalRing is a denormalised copy that can be set even when SpotId isn't
        // (or disagree with the sighting it's linked to) — it takes priority, falling back to
        // the linked sighting's ring, matching LookupBirdQueryHandler's treatment of the same
        // table.
        var rows = await (
            from p in this.dbContext.Photos.AsNoTracking()
            join s in this.dbContext.Spotlogs.AsNoTracking() on p.SpotId equals (int?)s.SpotId into spotlogs
            from s in spotlogs.DefaultIfEmpty()
            let ring = p.MetalRing ?? (s != null ? s.MetalRing : null)
            join b in this.dbContext.Birds.AsNoTracking() on ring equals b.MetalRing into birds
            from b in birds.DefaultIfEmpty()
            // The gallery's sort key answers "what did the admin do most recently" — a photo's
            // sighting registered today should outrank one from a sighting registered last year,
            // even if the photo itself was uploaded later via a backdated import. Falling back to
            // Ts only kicks in for legacy rows with a null SubmissionTs (see
            // 0015_spotlog_submissionts_nullable.sql), where it's the closest available proxy.
            let sortDate = s != null ? (s.SubmissionTs ?? s.Ts) : (DateTime?)null
            orderby sortDate descending, p.Id descending
            select new
            {
                p.Id,
                p.PhotoName,
                Ring = ring,
                p.SpotId,
                SightedTs = s != null ? (DateTime?)s.Ts : null,
                SubmissionTs = s != null ? s.SubmissionTs : null,
                BirdColour = b != null ? b.ColourRingColour : null,
                BirdCode = b != null ? b.ColourRingCode : null,
            })
            .Skip(boundedSkip)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Building the display ring string is cheap once bounded to a single page — same reason
        // SightingsQueryHandler does this after ToListAsync rather than in the query. A
        // whitespace-only ring — on either side of the `??` above (a blank legacy
        // photo.MetalRing or spotlog.MetalRing) — survives the null-coalesce untouched (it isn't
        // null, just blank), so it's normalised to null here to be treated the same as a missing
        // ring instead of rendering an empty label.
        var items = rows.Select(r =>
        {
            var ring = string.IsNullOrWhiteSpace(r.Ring) ? null : r.Ring;
            return new GalleryPhotoDto(
                r.Id,
                r.PhotoName,
                $"/photos/{Uri.EscapeDataString(r.PhotoName)}",
                $"/photos/thumb/{Uri.EscapeDataString(r.PhotoName)}",
                ring,
                ColourRingCode.DisplayRing(r.BirdColour, r.BirdCode, ring),
                r.SpotId,
                r.SightedTs,
                r.SightedTs?.ToBritishDate(),
                r.SubmissionTs,
                r.SubmissionTs?.ToBritishDate());
        }).ToList();

        return new GalleryPhotosResponse(items, totalCount, page, pageSize);
    }
}
