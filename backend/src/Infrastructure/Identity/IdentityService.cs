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
    // Deliberately does NOT also enforce Identity's account lockout: this app has effectively one
    // admin account, and /auth/login is already rate-limited per IP (RateLimiting.LoginPolicy).
    // Layering a low-threshold account lockout on top would let anyone who merely knows the admin
    // username — not even a valid password — lock out the one real admin indefinitely, from a
    // single IP, well within the rate limiter's own budget (a handful of wrong passwords every
    // few minutes, forever). That trade — turning "slow down credential stuffing" into "trivial
    // permanent admin denial of service" — is a net loss for a single-admin deployment; the IP
    // rate limiter is the actual brute-force defence here.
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

        if (!await this.userManager.CheckPasswordAsync(user, password))
        {
            return null;
        }

        var roles = await this.userManager.GetRolesAsync(user);

        return new(
            user.Id,
            user.UserName ?? emailOrUsername,
            user.Email,
            roles.ToList());
    }
}
