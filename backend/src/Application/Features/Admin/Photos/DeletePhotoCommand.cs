namespace Application.Features.Admin.Photos;

using MediatR;

public sealed record DeletePhotoCommand(int PhotoId) : IRequest;
