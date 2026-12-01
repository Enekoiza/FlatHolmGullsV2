namespace Application.Features.Admin.Photos;

using MediatR;

public enum GalleryPhotoFilter
{
    All,

    /// <summary>Not yet looked at by an administrator.</summary>
    Pending,

    Hidden,

    /// <summary>Reported at least once.</summary>
    Reported,
}

public sealed record GalleryPhotosQuery(int Page = 1, int PageSize = 100, GalleryPhotoFilter Filter = GalleryPhotoFilter.All)
    : IRequest<GalleryPhotosResponse>;
