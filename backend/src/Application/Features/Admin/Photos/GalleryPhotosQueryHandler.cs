namespace Application.Features.Admin.Photos;

using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class GalleryPhotosQueryHandler : IRequestHandler<GalleryPhotosQuery, GalleryPhotosResponse>
{
    private readonly IApplicationDbContext dbContext;

    public GalleryPhotosQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<GalleryPhotosResponse> Handle(GalleryPhotosQuery request, CancellationToken cancellationToken)
    {
        var photos = await this.dbContext.Photos.AsNoTracking().ToListAsync(cancellationToken);

        var spotIds = photos.Where(p => p.SpotId != null).Select(p => p.SpotId!.Value).Distinct().ToList();
        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => spotIds.Contains(s.SpotId))
            .ToDictionaryAsync(s => s.SpotId, cancellationToken);

        // photo.MetalRing is a denormalised copy that can be set even when SpotId isn't (or
        // disagree with the spotlog it's linked to) — it takes priority, falling back to the
        // linked sighting's ring, matching LookupBirdQueryHandler's treatment of the same table.
        var rings = photos
            .Select(p => ResolveRing(p, spotlogs))
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => rings.Contains(b.MetalRing))
            .ToDictionaryAsync(b => b.MetalRing, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var items = photos
            .Select(p => Map(p, spotlogs, birds))
            .OrderByDescending(i => i.SortDate)
            .ThenByDescending(i => i.Id)
            .Select(i => i.Dto)
            .ToList();

        return new GalleryPhotosResponse(items, items.Count);
    }

    private static string? ResolveRing(Photo photo, Dictionary<int, Spotlog> spotlogs)
    {
        if (!string.IsNullOrWhiteSpace(photo.MetalRing))
        {
            return photo.MetalRing;
        }

        return photo.SpotId != null && spotlogs.TryGetValue(photo.SpotId.Value, out var spotlog)
            ? spotlog.MetalRing
            : null;
    }

    private static (GalleryPhotoDto Dto, int Id, DateTime? SortDate) Map(
        Photo photo, Dictionary<int, Spotlog> spotlogs, Dictionary<string, BirdBto> birds)
    {
        Spotlog? spotlog = photo.SpotId != null && spotlogs.TryGetValue(photo.SpotId.Value, out var s) ? s : null;
        var ring = ResolveRing(photo, spotlogs);
        var bird = ring != null && birds.TryGetValue(ring, out var b) ? b : null;

        var displayRing = bird != null
            ? string.Join(" ", new[] { bird.ColourRingColour, bird.ColourRingCode }.Where(p => !string.IsNullOrWhiteSpace(p)))
            : null;
        if (string.IsNullOrWhiteSpace(displayRing))
        {
            displayRing = ring;
        }

        var sortDate = spotlog?.SubmissionTs ?? spotlog?.Ts;

        var dto = new GalleryPhotoDto(
            photo.Id,
            photo.PhotoName,
            $"/photos/{Uri.EscapeDataString(photo.PhotoName)}",
            ring,
            displayRing,
            photo.SpotId,
            spotlog?.Ts,
            spotlog?.Ts.ToBritishDate(),
            spotlog?.SubmissionTs,
            spotlog?.SubmissionTs?.ToBritishDate());

        return (dto, photo.Id, sortDate);
    }
}
