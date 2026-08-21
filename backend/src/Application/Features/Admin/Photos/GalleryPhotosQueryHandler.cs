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

        var totalCount = await this.dbContext.Photos.CountAsync(cancellationToken);

        // A single server-side left join, ordered and paged in SQL — see SightingsQueryHandler
        // for why this replaces loading the whole `photo` table into memory and following up
        // with IN(...) lookups: photo can hold more rows than spotlog (up to
        // PhotoUploadOptions.MaxFileCount per sighting), so that pattern doesn't scale here
        // either. photo.MetalRing is a denormalised copy that can be set even when SpotId isn't
        // (or disagree with the sighting it's linked to) — it takes priority, falling back to
        // the linked sighting's ring, matching LookupBirdQueryHandler's treatment of the same
        // table.
        // Spotlog carries `text` columns (Notes, PlaceName) and BirdBto has a dozen fields beyond
        // the three used here — projecting each down before the join keeps them out of the
        // generated SQL's SELECT list entirely, rather than fetching and discarding them.
        // SpotId is projected as nullable here (it's a non-null PK on Spotlog) purely so the
        // unmatched side of the left join below has a genuine nullable scalar to null-check
        // against — EF Core can't translate a null-check against a projected anonymous type as a
        // whole (`s != null`), only against a nullable column.
        var spotlogRings = this.dbContext.Spotlogs.AsNoTracking()
            .Select(s => new { SpotId = (int?)s.SpotId, s.Ts, s.SubmissionTs, s.MetalRing });
        var birdRings = this.dbContext.Birds.AsNoTracking()
            .Select(b => new { b.MetalRing, b.ColourRingColour, b.ColourRingCode });

        var rows = await (
            from p in this.dbContext.Photos.AsNoTracking()
            join s in spotlogRings on p.SpotId equals s.SpotId into spotlogs
            from s in spotlogs.DefaultIfEmpty()
            let ring = p.MetalRing ?? (s.SpotId != null ? s.MetalRing : null)
            join b in birdRings on ring equals b.MetalRing into birds
            from b in birds.DefaultIfEmpty()
            // The gallery's sort key answers "what did the admin do most recently" — a photo's
            // sighting registered today should outrank one from a sighting registered last year,
            // even if the photo itself was uploaded later via a backdated import. Falling back to
            // Ts only kicks in for legacy rows with a null SubmissionTs (see
            // 0015_spotlog_submissionts_nullable.sql), where it's the closest available proxy.
            let sortDate = s.SpotId != null ? (s.SubmissionTs ?? s.Ts) : (DateTime?)null
            orderby sortDate descending, p.Id descending
            select new
            {
                p.Id,
                p.PhotoName,
                Ring = ring,
                p.SpotId,
                SightedTs = s.SpotId != null ? (DateTime?)s.Ts : null,
                SubmissionTs = s.SpotId != null ? s.SubmissionTs : null,
                BirdColour = b != null ? b.ColourRingColour : null,
                BirdCode = b != null ? b.ColourRingCode : null,
            })
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(cancellationToken);

        // Building the display ring string is cheap once bounded to a single page — same reason
        // SightingsQueryHandler does this after ToListAsync rather than in the query. A
        // whitespace-only legacy spotlog.MetalRing survives the query's null-coalesce (it isn't
        // null, just blank) — normalised to null here so the frontend's "Unattributed" fallback
        // catches it instead of rendering an empty label.
        var items = rows.Select(r =>
        {
            var ring = string.IsNullOrWhiteSpace(r.Ring) ? null : r.Ring;
            return new GalleryPhotoDto(
                r.Id,
                r.PhotoName,
                $"/photos/{Uri.EscapeDataString(r.PhotoName)}",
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
