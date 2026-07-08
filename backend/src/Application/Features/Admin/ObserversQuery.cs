namespace Application.Features.Admin;

using MediatR;

public sealed record ObserversQuery : IRequest<IReadOnlyList<ObserverDto>>;
