namespace Application.Features.Admin;

using MediatR;

public sealed record SightingsQuery : IRequest<IReadOnlyList<SightingRowDto>>;
