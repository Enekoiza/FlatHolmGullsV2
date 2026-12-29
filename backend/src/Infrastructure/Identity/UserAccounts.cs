namespace Infrastructure.Identity;

using Application.Abstractions;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

public sealed class UserAccounts : IUserAccounts
{
    private readonly UserManager<IdentityUser> userManager;
    private readonly AdminSeedOptions adminOptions;
    private readonly FlatHolmGullsDbContext dbContext;

    public UserAccounts(
        UserManager<IdentityUser> userManager,
        IOptions<AdminSeedOptions> adminOptions,
        FlatHolmGullsDbContext dbContext)
    {
        this.userManager = userManager;
        this.dbContext = dbContext;
        this.adminOptions = adminOptions.Value;
    }

    public async Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByEmailAsync(email);
        return user is null ? null : await this.ToAccountAsync(user);
    }

    public async Task<UserAccount?> FindByIdAsync(string userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        return user is null ? null : await this.ToAccountAsync(user);
    }

    public bool IsReservedEmail(string email) =>
        string.Equals(email, this.adminOptions.Email?.Trim(), StringComparison.OrdinalIgnoreCase)
        || string.Equals(email, this.adminOptions.UserName?.Trim(), StringComparison.OrdinalIgnoreCase);

    public async Task<UserAccount?> CreateUnconfirmedAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The unique index on the user name is what settles two registrations of one address.
        var user = new IdentityUser { UserName = email, Email = email };
        var result = await this.userManager.CreateAsync(user);
        return result.Succeeded ? await this.ToAccountAsync(user) : null;
    }

    public async Task<bool> CheckPasswordAsync(string userId, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        return user is not null && await this.userManager.CheckPasswordAsync(user, password);
    }

    public async Task<IReadOnlyList<UserAccount>> ListAsync(
        IReadOnlyCollection<string> userIds, CancellationToken cancellationToken)
    {
        // Only public accounts are listed, so none of these is the administrator.
        return await this.dbContext.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new UserAccount(u.Id, u.Email ?? u.UserName!, false, u.EmailConfirmed))
            .ToListAsync(cancellationToken);
    }

    public async Task EndSessionsAsync(string userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        if (user is not null)
        {
            await this.userManager.UpdateSecurityStampAsync(user);
        }
    }

    public async Task DeleteAsync(string userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        if (user is not null)
        {
            await this.userManager.DeleteAsync(user);
        }
    }

    public async Task DeleteUnconfirmedAsync(string userId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        if (user is { EmailConfirmed: false })
        {
            await this.userManager.DeleteAsync(user);
        }
    }

    public async Task<AuthenticatedUser?> SetPasswordAsync(
        string userId, string password, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByIdAsync(userId);
        if (user is null)
        {
            return null;
        }

        user.PasswordHash = this.userManager.PasswordHasher.HashPassword(user, password);
        user.EmailConfirmed = true;
        user.AccessFailedCount = 0;
        user.LockoutEnd = null;

        // Saves the changes above along with the new stamp.
        var result = await this.userManager.UpdateSecurityStampAsync(user);
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                $"Could not set the password: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }

        var roles = await this.userManager.GetRolesAsync(user);
        return new(user.Id, user.UserName!, user.Email, roles.ToList(), user.SecurityStamp ?? "");
    }

    public async Task<bool> IsSessionValidAsync(string userId, string sessionKey, CancellationToken cancellationToken)
    {
        var account = await this.dbContext.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new
            {
                u.SecurityStamp,
                Banned = this.dbContext.UserProfiles.Any(p => p.UserId == u.Id && p.BannedTs != null),
            })
            .SingleOrDefaultAsync(cancellationToken);

        return account is { Banned: false } && AuthenticatedUser.SessionKey(account.SecurityStamp) == sessionKey;
    }

    private async Task<UserAccount> ToAccountAsync(IdentityUser user) =>
        new(
            user.Id,
            user.Email ?? user.UserName!,
            await this.userManager.IsInRoleAsync(user, AdminSeeder.AdminRole),
            user.EmailConfirmed);
}
