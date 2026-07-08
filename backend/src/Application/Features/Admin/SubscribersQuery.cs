namespace Application.Features.Admin;

using MediatR;

public sealed record SubscribersQuery : IRequest<IReadOnlyList<SubscriberDto>>;
