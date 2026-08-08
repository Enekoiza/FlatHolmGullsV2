namespace Application.Features.Subscriptions;

using MediatR;

public sealed record MySubscriptionsQuery(string Token) : IRequest<MySubscriptionsResponse>;
