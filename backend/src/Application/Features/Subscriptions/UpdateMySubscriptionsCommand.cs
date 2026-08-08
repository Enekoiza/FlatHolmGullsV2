namespace Application.Features.Subscriptions;

using MediatR;

public sealed record UpdateMySubscriptionsCommand(string Token, IReadOnlyList<SubscriptionUpdate> Updates) : IRequest;

public sealed record SubscriptionUpdate(int Id, bool IsActive);
