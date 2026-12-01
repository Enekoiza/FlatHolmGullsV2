namespace Application.Features.Admin.Photos;

public sealed record GalleryPhotoDto(
    int Id,
    string PhotoName,
    string Url,
    string ThumbnailUrl,
    string? MetalRing,
    string? DisplayRing,
    int? SpotId,
    DateTime? SightedDate,
    string? SightedDateDisplay,
    DateTime? SubmissionDate,
    string? SubmissionDateDisplay,
    bool IsHidden,
    DateTime? ReviewedAt,
    int ReportCount,
    DateTime? LastReportedAt);
