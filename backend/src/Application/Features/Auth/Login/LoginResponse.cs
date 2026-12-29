namespace Application.Features.Auth.Login;

public sealed record LoginResponse(
    string AccessToken,
    DateTime ExpiresAtUtc,
    string Role,
    string? FirstName,
    string? Surname,
    string? Email,
    string TokenType = "Bearer");
