namespace Api.Endpoints;

using System.Security.Claims;
using Application.Features.Account;
using MediatR;

public static class AccountEndpoints
{
    public const string PublicUserPolicy = "PublicUser";

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account").WithTags("Account").RequireAuthorization(PublicUserPolicy);

        group.MapGet("/history", async (ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new HistoryQuery(UserId(user)), ct)))
            .WithName("AccountHistory")
            .WithSummary("The sightings sent with this account, or anonymously with its email.")
            .Produces<IReadOnlyList<HistoryItem>>();

        group.MapDelete("/history/{spotId:int}/email", async (int spotId, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DisownSightingCommand(UserId(user), spotId), ct);
                return Results.NoContent();
            })
            .WithName("DisownSighting")
            .WithSummary("Remove this account's email from an anonymous sighting that is not theirs.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return app;
    }

    private static string UserId(ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier)!;
}
