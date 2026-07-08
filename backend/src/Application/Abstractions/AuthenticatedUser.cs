namespace Application.Abstractions;

public sealed record AuthenticatedUser(string UserId, string UserName, string? Email, IReadOnlyList<string> Roles);
