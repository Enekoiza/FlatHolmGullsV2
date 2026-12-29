namespace Api.Endpoints;

using Application.Features.Auth.Login;
using Application.Features.Auth.Register;
using MediatR;
using Microsoft.AspNetCore.RateLimiting;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/auth").WithTags("Auth");

        group.MapPost("/login", async (LoginRequest request, ISender sender, CancellationToken ct) =>
            {
                var response = await sender.Send(new LoginCommand(request.EmailOrUsername, request.Password), ct);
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

        return app;
    }
}
