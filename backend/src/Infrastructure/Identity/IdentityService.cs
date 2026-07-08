namespace Infrastructure.Identity;

using Application.Abstractions;
using Microsoft.AspNetCore.Identity;

public sealed class IdentityService : IIdentityService
{
    private readonly UserManager<IdentityUser> userManager;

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
