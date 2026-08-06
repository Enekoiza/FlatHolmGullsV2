namespace Application.Features.Admin.Spotlogs;

using MediatR;

public sealed record ListSpotlogsQuery(string MetalRing) : IRequest<IReadOnlyList<AdminSpotlogDto>>;
