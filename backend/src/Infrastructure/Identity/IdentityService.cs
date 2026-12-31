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
    //
    // Account lockout applies to public accounts only, never to the administrator: there is
    // effectively one admin account, so locking it would let anyone who merely knows its username —
    // not even a valid password — shut the real admin out indefinitely. The IP rate limiter
    // (RateLimiting.LoginPolicy) is the brute-force defence there.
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

        // An account that never set a password costs the same as a wrong password, for the same
        // reason as above.
        if (user?.PasswordHash is null)
        {
            this.userManager.PasswordHasher.VerifyHashedPassword(new IdentityUser(), DummyPasswordHash, password);
            return null;
        }

        var roles = await this.userManager.GetRolesAsync(user);
        var canBeLocked = !roles.Contains(AdminSeeder.AdminRole);

        if (canBeLocked && await this.userManager.IsLockedOutAsync(user))
        {
            this.userManager.PasswordHasher.VerifyHashedPassword(new IdentityUser(), DummyPasswordHash, password);
            return null;
        }

        if (!await this.userManager.CheckPasswordAsync(user, password))
        {
            if (canBeLocked)
            {
                await this.userManager.AccessFailedAsync(user);
            }

            return null;
        }

        if (canBeLocked && user.AccessFailedCount > 0)
        {
            await this.userManager.ResetAccessFailedCountAsync(user);
        }

        return new(
            user.Id,
            user.UserName ?? emailOrUsername,
            user.Email,
            roles.ToList(),
            user.SecurityStamp ?? "");
    }
}
