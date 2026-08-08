namespace Api.Endpoints;

using Application.Features.Subscriptions;
using MediatR;

public static class SubscriptionEndpoints
{
    public static IEndpointRouteBuilder MapSubscriptionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/subscriptions")
            .WithTags("Subscriptions")
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.SubscriptionsPolicy);

        group.MapGet("/{token}", async (string token, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new MySubscriptionsQuery(token), ct)))
            .WithName("MySubscriptions")
            .WithSummary("The gulls a given email preference token is subscribed to.")
            .Produces<MySubscriptionsResponse>()
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapPut("/{token}", async (string token, UpdateMySubscriptionsRequest body, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new UpdateMySubscriptionsCommand(token, body.Subscriptions), ct);
                return Results.NoContent();
            })
            .WithName("UpdateMySubscriptions")
            .WithSummary("Enable or disable which gulls this email preference token is subscribed to.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }
}
