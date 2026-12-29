namespace Application.Abstractions;

using System.Security.Cryptography;
using System.Text;

public sealed record AuthenticatedUser(string UserId, string UserName, string? Email, IReadOnlyList<string> Roles, string SecurityStamp)
{
    /// <summary>The claim that ties a token to the account's current security stamp.</summary>
    public const string SessionClaim = "session";

    public static string SessionKey(string? securityStamp) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(securityStamp ?? "")));

    public const string AdminRoleName = "Admin";

    public bool IsAdmin => Roles.Contains(AdminRoleName);
}
