namespace Application.Features.Admin.Photos;

using Application.Abstractions;
using Application.Common;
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
        var (page, pageSize, boundedSkip) = Pagination.Clamp(request.Page, request.PageSize, MaxPageSize);

        var filtered = request.Filter switch
        {
            GalleryPhotoFilter.Pending => this.dbContext.Photos.Where(p => p.ReviewedAt == null),
            GalleryPhotoFilter.Hidden => this.dbContext.Photos.Where(p => p.IsHidden),
            GalleryPhotoFilter.Reported => this.dbContext.Photos.Where(p => p.ReportCount > 0 && (p.ReviewedAt == null || p.LastReportedAt > p.ReviewedAt)),
            _ => this.dbContext.Photos,
        };

        var totalCount = await filtered.CountAsync(cancellationToken);

        // An out-of-range page (boundedSkip at or past the last row) always yields an empty
        // page — skip straight to that rather than paying for the join/order/skip/take below.
        // The echoed page is the caller's own (clamped only to >= 1) — see SightingsQueryHandler
        // for why it isn't adjusted to the real last page instead.
        if (boundedSkip >= totalCount)
        {
            return new GalleryPhotosResponse([], totalCount, page, pageSize);
        }

        // A single server-side left join, ordered and paged in SQL — see SightingsQueryHandler
        // for why this replaces loading the whole `photo` table into memory and following up
        // with IN(...) lookups: photo can hold more rows than spotlog (up to
        // PhotoUploadOptions.MaxFileCount per sighting), so that pattern doesn't scale here
        // either. photo.MetalRing is a denormalised copy that can be set even when SpotId isn't
        // (or disagree with the sighting it's linked to) — it takes priority, falling back to
        // the linked sighting's ring, matching LookupBirdQueryHandler's treatment of the same
        // table. Like SightingsQueryHandler's short-circuit above, this assumes the join is
        // many-to-one throughout (Spotlog.SpotId and Bird.MetalRing are both primary keys) so
        // totalCount (the count of the filtered query above) still matches the joined result's row count.
        var rows = await (
            from p in filtered.AsNoTracking()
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
                p.IsHidden,
                p.ReviewedAt,
                p.ReportCount,
                p.LastReportedAt,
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
                $"/admin/photos/{r.Id}/file",
                $"/admin/photos/{r.Id}/thumb",
                ring,
                ColourRingCode.DisplayRing(r.BirdColour, r.BirdCode, ring),
                r.SpotId,
                r.SightedTs,
                r.SightedTs?.ToBritishDate(),
                r.SubmissionTs,
                r.SubmissionTs?.ToBritishDate(),
                r.IsHidden,
                r.ReviewedAt,
                r.ReportCount,
                r.LastReportedAt);
        }).ToList();

        return new GalleryPhotosResponse(items, totalCount, page, pageSize);
    }
}
