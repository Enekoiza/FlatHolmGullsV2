namespace Application.Features.Admin.Birds;

using MediatR;

public sealed record GetBirdQuery(string MetalRing) : IRequest<AdminBirdDto>;
