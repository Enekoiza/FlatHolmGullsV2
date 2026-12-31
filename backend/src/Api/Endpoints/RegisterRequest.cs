namespace Api.Endpoints;

public sealed record RegisterRequest(string? FirstName, string? Surname, string? Email);
