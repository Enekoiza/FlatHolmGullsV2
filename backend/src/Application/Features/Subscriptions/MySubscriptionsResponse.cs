namespace Application.Features.Subscriptions;

public sealed record MySubscriptionsResponse(string Email, IReadOnlyList<SubscriptionDto> Subscriptions);

public sealed record SubscriptionDto(int Id, string Ring, bool IsActive);
