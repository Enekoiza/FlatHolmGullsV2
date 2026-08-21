namespace Application.Features.Admin.Photos;

public sealed record GalleryPhotosResponse(IReadOnlyList<GalleryPhotoDto> Photos, int TotalCount);
