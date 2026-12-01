namespace Application.Features.Admin.Photos;

using MediatR;

public enum GalleryPhotoFilter
{
    All,

    /// <summary>Not yet looked at by an administrator.</summary>
    Pending,

    Hidden,

    /// <summary>Reported since an administrator last reviewed it (or never reviewed). Reviewing does not reset ReportCount; a newer report brings it back.</summary>
    Reported,
}

public sealed record GalleryPhotosQuery(int Page = 1, int PageSize = 100, GalleryPhotoFilter Filter = GalleryPhotoFilter.All)
    : IRequest<GalleryPhotosResponse>;
