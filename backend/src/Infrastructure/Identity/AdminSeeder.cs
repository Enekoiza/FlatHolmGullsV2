namespace Infrastructure.Identity;

using Application.Abstractions;

using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public static class AdminSeeder
{
    public const string AdminRole = AuthenticatedUser.AdminRoleName;

    /// <summary>
    /// Ensures the <c>Admin</c> role and the configured admin user exist.
    /// Idempotent: on a first run it creates them, afterwards it is a no-op.
    /// Credentials come from the <c>Admin</c> configuration section
    /// (<c>Admin__Email</c> / <c>Admin__Password</c>). If no password is set,
    /// seeding is skipped so the app still starts.
    /// </summary>
    public static async Task SeedAdminAsync(this IServiceProvider services, CancellationToken cancellationToken = default)
    {
        using var scope = services.CreateScope();
        var provider = scope.ServiceProvider;
        var logger = provider.GetRequiredService<ILoggerFactory>().CreateLogger("AdminSeeder");
        var options = provider.GetRequiredService<IOptions<AdminSeedOptions>>().Value;

        var userName = options.UserName?.Trim();
        var email = string.IsNullOrWhiteSpace(options.Email) ? null : options.Email.Trim();
        var password = options.Password;

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogWarning(
                "Admin seeding skipped: set Admin__UserName and Admin__Password to create the admin user.");
            return;
        }

        var roleManager = provider.GetRequiredService<RoleManager<IdentityRole>>();
        if (!await roleManager.RoleExistsAsync(AdminRole))
        {
            var roleResult = await roleManager.CreateAsync(new IdentityRole(AdminRole));
            if (!roleResult.Succeeded)
            {
                logger.LogError(
                    "Failed to create the '{Role}' role: {Errors}",
                    AdminRole,
                    string.Join("; ", roleResult.Errors.Select(e => e.Description)));
                return;
            }
        }

        var userManager = provider.GetRequiredService<UserManager<IdentityUser>>();

        var existing = await userManager.FindByNameAsync(userName)
                       ?? (email is null ? null : await userManager.FindByEmailAsync(email));
        if (existing is not null)
        {
            if (!await userManager.IsInRoleAsync(existing, AdminRole))
            {
                await userManager.AddToRoleAsync(existing, AdminRole);
            }

            logger.LogInformation("Admin user '{UserName}' already exists; seeding skipped.", userName);
            return;
        }

        var user = new IdentityUser
        {
            UserName = userName,
            Email = email,
            EmailConfirmed = true,
        };

        var createResult = await userManager.CreateAsync(user, password);
        if (!createResult.Succeeded)
        {
            logger.LogError(
                "Failed to create the admin user '{UserName}': {Errors}",
                userName,
                string.Join("; ", createResult.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(user, AdminRole);
        logger.LogInformation("Admin user '{UserName}' created and assigned the '{Role}' role.", userName, AdminRole);
    }
}
