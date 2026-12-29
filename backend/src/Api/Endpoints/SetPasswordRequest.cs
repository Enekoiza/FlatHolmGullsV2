namespace Api.Endpoints;

public sealed record SetPasswordRequest(string? Token, string? Password);
