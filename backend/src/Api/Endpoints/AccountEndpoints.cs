namespace Api.Endpoints;

using System.Security.Claims;
using Api.Common;
using Application.Features.Account;
using Application.Features.Auth.Login;
using MediatR;

public static class AccountEndpoints
{
    public const string PublicUserPolicy = "PublicUser";

    public static IEndpointRouteBuilder MapAccountEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/account").WithTags("Account").RequireAuthorization(PublicUserPolicy);

        group.MapGet("/", async (ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new AccountDetailsQuery(UserId(user)), ct)))
            .WithName("AccountDetails")
            .WithSummary("The signed-in user's name and email.")
            .Produces<AccountDetails>();

        group.MapPut("/", async (UpdateAccountRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new UpdateAccountCommand(UserId(user), request.FirstName ?? "", request.Surname ?? ""), ct)))
            .WithName("UpdateAccount")
            .WithSummary("Change the signed-in user's name.")
            .Produces<AccountDetails>()
            .ProducesProblem(StatusCodes.Status400BadRequest);

        group.MapPut("/password", async (ChangePasswordRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(
                    new ChangePasswordCommand(
                        UserId(user), request.CurrentPassword ?? "", request.NewPassword ?? "", request.KeepSignedIn),
                    ct)))
            .RequireRateLimiting(RateLimiting.AccountPolicy)
            .WithName("ChangePassword")
            .WithSummary("Change the password; other sessions end and a new one is returned.")
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/delete", async (DeleteAccountRequest request, ClaimsPrincipal user, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new DeleteMyAccountCommand(UserId(user), request.Password ?? ""), ct);
                return Results.NoContent();
            })
            .RequireRateLimiting(RateLimiting.AccountPolicy)
            .WithName("DeleteAccount")
            .WithSummary("Delete the account and its subscriptions. Sightings are kept.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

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
