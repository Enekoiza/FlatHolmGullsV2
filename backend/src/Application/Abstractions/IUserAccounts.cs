namespace Application.Abstractions;

/// <summary>The Identity side of public accounts. Profile data lives in the application's own tables.</summary>
public interface IUserAccounts
{
    Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken);

    /// <summary>Whether the address belongs to the administrator, which nobody may register.</summary>
    bool IsReservedEmail(string email);

    /// <summary>Creates an account with no password yet; null when the address was already taken or Identity refused it.</summary>
    Task<UserAccount?> CreateUnconfirmedAsync(string email, CancellationToken cancellationToken);

    Task<UserAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken);

    Task DeleteAsync(string userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<UserAccount>> ListAsync(IReadOnlyCollection<string> userIds, CancellationToken cancellationToken);

    /// <summary>Stops every session issued so far from being accepted.</summary>
    Task EndSessionsAsync(string userId, CancellationToken cancellationToken);

    Task<bool> CheckPasswordAsync(string userId, string password, CancellationToken cancellationToken);

    /// <summary>Whether a token issued with this session key still stands for a usable account.</summary>
    Task<bool> IsSessionValidAsync(string userId, string sessionKey, CancellationToken cancellationToken);

    /// <summary>
    /// Sets the password, confirms the email and lifts any lockout. Sessions issued before stop
    /// being valid. Null when the account no longer exists.
    /// </summary>
    Task<AuthenticatedUser?> SetPasswordAsync(string userId, string password, CancellationToken cancellationToken);

    /// <summary>Deletes the account only if its email was never confirmed.</summary>
    Task DeleteUnconfirmedAsync(string userId, CancellationToken cancellationToken);
}

public sealed record UserAccount(string UserId, string Email, bool IsAdmin, bool IsConfirmed);
