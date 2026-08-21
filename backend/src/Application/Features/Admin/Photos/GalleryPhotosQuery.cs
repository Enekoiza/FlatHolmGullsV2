namespace Application.Features.Admin.Photos;

using MediatR;

public sealed record GalleryPhotosQuery : IRequest<GalleryPhotosResponse>;
