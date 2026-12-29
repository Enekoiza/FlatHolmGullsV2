namespace Infrastructure.Identity;

using Application.Abstractions;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

public sealed class UserAccounts : IUserAccounts
{
    private readonly UserManager<IdentityUser> userManager;
    private readonly AdminSeedOptions adminOptions;

    public UserAccounts(UserManager<IdentityUser> userManager, IOptions<AdminSeedOptions> adminOptions)
    {
        this.userManager = userManager;
        this.adminOptions = adminOptions.Value;
    }

    public async Task<UserAccount?> FindByEmailAsync(string email, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByEmailAsync(email);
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

    private async Task<UserAccount> ToAccountAsync(IdentityUser user) =>
        new(
            user.Id,
            user.Email ?? user.UserName!,
            await this.userManager.IsInRoleAsync(user, AdminSeeder.AdminRole),
            user.EmailConfirmed);
}
