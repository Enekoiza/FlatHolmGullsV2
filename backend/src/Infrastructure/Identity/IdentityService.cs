namespace Infrastructure.Identity;

using Application.Abstractions;
using Microsoft.AspNetCore.Identity;

public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<IdentityUser> userManager;

    // A fixed, valid-format password hash with no real password behind it — verified through the
    // same PasswordHasher a genuine failed check would use, whenever the submitted username
    // doesn't exist. Without this, a nonexistent-username attempt returns as soon as the two DB
    // lookups fail, while a real-username-wrong-password attempt additionally pays for
    // CheckPasswordAsync's deliberately expensive PBKDF2 comparison — a timing side-channel an
    // attacker could use to enumerate which usernames exist on an anonymous /auth/login endpoint.
    private static readonly string DummyPasswordHash =
        new PasswordHasher<IdentityUser>().HashPassword(new IdentityUser(), Guid.NewGuid().ToString());

    public IdentityService(UserManager<IdentityUser> userManager)
    {
        this.userManager = userManager;
    }

    public async Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string emailOrUsername,
        string password,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var user = await this.userManager.FindByEmailAsync(emailOrUsername)
                   ?? await this.userManager.FindByNameAsync(emailOrUsername);

        if (user is null)
        {
            this.userManager.PasswordHasher.VerifyHashedPassword(new IdentityUser(), DummyPasswordHash, password);
            return null;
        }

        // UserManager.CheckPasswordAsync only verifies the hash — unlike SignInManager (not used
        // here, since this app issues its own JWTs rather than cookie sign-in), it never touches
        // the lockout store or failure counter. Without doing that ourselves, IdentityOptions'
        // lockout settings (below) are configured but never actually enforced, leaving only the
        // rate limiter on /auth/login as a brute-force defence.
        if (await this.userManager.IsLockedOutAsync(user))
        {
            return null;
        }

        if (!await this.userManager.CheckPasswordAsync(user, password))
        {
            await this.userManager.AccessFailedAsync(user);
            return null;
        }

        if (await this.userManager.GetAccessFailedCountAsync(user) > 0)
        {
            await this.userManager.ResetAccessFailedCountAsync(user);
        }

        var roles = await this.userManager.GetRolesAsync(user);

        return new(
            user.Id,
            user.UserName ?? emailOrUsername,
            user.Email,
            roles.ToList());
    }
}
