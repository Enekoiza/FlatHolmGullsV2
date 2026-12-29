namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Shouldly;
using Xunit;

public sealed class AccountLockoutTests : IntegrationTestBase
{
    public AccountLockoutTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private async Task<HttpStatusCode> LoginAsync(string emailOrUsername, string password) =>
        (await this.CreateClient().PostAsJsonAsync("/auth/login", new { emailOrUsername, password })).StatusCode;

    [Fact]
    public async Task A_user_is_locked_after_five_failures()
    {
        await this.CreateUserAsync("ann@example.test");
        for (var attempt = 0; attempt < 5; attempt++)
        {
            await this.LoginAsync("ann@example.test", "wrong password here");
        }

        (await this.LoginAsync("ann@example.test", UserPassword)).ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task The_administrator_is_never_locked()
    {
        for (var attempt = 0; attempt < 8; attempt++)
        {
            await this.LoginAsync(FlatHolmGullsWebAppFactory.AdminUserName, "wrong password here");
        }

        (await this.LoginAsync(FlatHolmGullsWebAppFactory.AdminUserName, FlatHolmGullsWebAppFactory.AdminPassword))
            .ShouldBe(HttpStatusCode.OK);
    }
}
