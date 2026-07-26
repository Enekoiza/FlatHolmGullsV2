namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.Auth.Login;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// RequireAuthorization() alone only checks the caller holds a valid token — not that the
/// token's role is Admin. A user that authenticates successfully but was never assigned the
/// Admin role must still be refused by every /admin/* route.
/// </summary>
public sealed class AdminAuthorizationRoleTests : IntegrationTestBase
{
    public AdminAuthorizationRoleTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task An_authenticated_user_without_the_admin_role_is_forbidden_from_admin_routes()
    {
        const string userName = "no-role-user";
        const string password = "Not-An-Admin-P4ssword!";

        using (var scope = this.Factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();
            var existing = await userManager.FindByNameAsync(userName);
            if (existing is null)
            {
                var user = new IdentityUser { UserName = userName, Email = "no-role@example.test", EmailConfirmed = true };
                var result = await userManager.CreateAsync(user, password);
                result.Succeeded.ShouldBeTrue(string.Join("; ", result.Errors.Select(e => e.Description)));
            }
        }

        var client = this.CreateClient();
        var login = await client.PostAsJsonAsync("/auth/login", new LoginRequest(userName, password));
        login.EnsureSuccessStatusCode();
        var loginResponse = await login.Content.ReadFromJsonAsync<LoginResponse>();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", loginResponse!.AccessToken);

        var response = await client.GetAsync("/admin/overview");

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
