namespace Api.Endpoints;

using Application.Features.Auth.ForgotPassword;
using Application.Features.Auth.Login;
using Application.Features.Auth.Register;
using Application.Features.Auth.SetPassword;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, ISender sender, CancellationToken ct) =>
            {
                var response = await sender.Send(new LoginCommand(request.EmailOrUsername, request.Password, request.KeepSignedIn), ct);
                return Results.Ok(response);
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.LoginPolicy)
            .WithName("Login")
            .WithSummary("Authenticate and receive a JWT bearer token.")
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status401Unauthorized);

        group.MapPost("/register", async (RegisterRequest request, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(
                    new RegisterCommand(request.FirstName ?? "", request.Surname ?? "", request.Email ?? ""), ct);
                return Results.Accepted();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.AccountPolicy)
            .WithName("Register")
            .WithSummary("Create an account; a link to set its password is emailed.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/set-password", async (SetPasswordRequest request, ISender sender, CancellationToken ct) =>
                Results.Ok(await sender.Send(new SetPasswordCommand(request.Token ?? "", request.Password ?? ""), ct)))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.AccountPolicy)
            .WithName("SetPassword")
            .WithSummary("Set an account's password with the emailed link, and sign in.")
            .Produces<LoginResponse>()
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        group.MapPost("/forgot-password", async (ForgotPasswordRequest request, ISender sender, CancellationToken ct) =>
            {
                await sender.Send(new ForgotPasswordCommand(request.Email ?? ""), ct);
                return Results.Accepted();
            })
            .AllowAnonymous()
            .RequireRateLimiting(RateLimiting.AccountPolicy)
            .WithName("ForgotPassword")
            .WithSummary("Email a link that sets a new password, if the address has an account.")
            .Produces(StatusCodes.Status202Accepted)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status429TooManyRequests);

        return app;
    }
}
