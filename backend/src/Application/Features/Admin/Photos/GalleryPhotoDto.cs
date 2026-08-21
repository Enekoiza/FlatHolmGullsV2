namespace Application.Features.Admin.Photos;

public sealed record GalleryPhotoDto(
    int Id,
    string PhotoName,
    string Url,
    string? MetalRing,
    string? DisplayRing,
    int? SpotId,
    DateTime? SightedDate,
    string? SightedDateDisplay,
    DateTime? SubmissionDate,
    string? SubmissionDateDisplay);
