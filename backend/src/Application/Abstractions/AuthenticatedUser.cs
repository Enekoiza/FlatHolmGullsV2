namespace Application.Abstractions;

public sealed record AuthenticatedUser(string UserId, string UserName, string? Email, IReadOnlyList<string> Roles)
{
    public const string AdminRoleName = "Admin";

    public bool IsAdmin => Roles.Contains(AdminRoleName);
}
