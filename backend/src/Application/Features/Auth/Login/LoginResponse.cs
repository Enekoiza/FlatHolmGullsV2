namespace Application.Features.Auth.Login;

public sealed record LoginResponse(string AccessToken, DateTime ExpiresAtUtc, string TokenType = "Bearer");
