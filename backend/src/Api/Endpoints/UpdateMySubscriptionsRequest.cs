namespace Api.Endpoints;

using Application.Features.Subscriptions;

public sealed record UpdateMySubscriptionsRequest(IReadOnlyList<SubscriptionUpdate> Subscriptions);
