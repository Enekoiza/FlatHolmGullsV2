namespace Application.Features.Admin.Photos;

using MediatR;

public sealed record GalleryPhotosQuery(int Page = 1, int PageSize = 100) : IRequest<GalleryPhotosResponse>;
