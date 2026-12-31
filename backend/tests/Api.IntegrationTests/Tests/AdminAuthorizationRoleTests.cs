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

    public static IEnumerable<object[]> AdminRoutes()
    {
        yield return new object[] { HttpMethod.Get, "/admin/overview" };
        yield return new object[] { HttpMethod.Get, "/admin/notification-recipients" };
        yield return new object[] { HttpMethod.Get, "/admin/birds?search=xx" };
        yield return new object[] { HttpMethod.Get, "/admin/photos" };
        yield return new object[] { HttpMethod.Get, "/admin/users" };
        yield return new object[] { HttpMethod.Post, "/admin/users/someone/ban" };
        yield return new object[] { HttpMethod.Post, "/admin/users/someone/unban" };
        yield return new object[] { HttpMethod.Delete, "/admin/users/someone" };
        yield return new object[] { HttpMethod.Put, "/admin/birds/DOES-NOT-EXIST" };
        yield return new object[] { HttpMethod.Get, "/admin/birds/DOES-NOT-EXIST" };
    }

    [Theory]
    [MemberData(nameof(AdminRoutes))]
    public async Task An_authenticated_user_without_the_admin_role_is_forbidden_from_admin_routes(HttpMethod method, string path)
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

        // A minimal (possibly invalid) body — the role check must reject before validation or
        // handler logic ever runs, so an empty PUT body is enough for this to matter.
        using var request = new HttpRequestMessage(method, path);
        if (method != HttpMethod.Get)
        {
            request.Content = JsonContent.Create(new { });
        }

        var response = await client.SendAsync(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}
