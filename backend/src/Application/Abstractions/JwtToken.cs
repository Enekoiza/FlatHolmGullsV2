namespace Application.Abstractions;

public sealed record JwtToken(string AccessToken, DateTime ExpiresAtUtc);
