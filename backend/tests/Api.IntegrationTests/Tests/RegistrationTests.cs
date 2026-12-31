namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Common;
using Api.IntegrationTests.Harness;
using Application.Features.Auth.Register;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class RegistrationTests : IntegrationTestBase
{
    public RegistrationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private Task<HttpResponseMessage> RegisterAsync(string email, string firstName = "Ann", string surname = "Observer") =>
        this.CreateClient().PostAsJsonAsync("/auth/register", new { firstName, surname, email });

    private async Task<T> QueryAsync<T>(Func<FlatHolmGullsDbContext, Task<T>> query)
    {
        using var scope = this.Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>());
    }

    [Fact]
    public async Task Register_sends_a_link_and_leaves_the_account_unconfirmed()
    {
        var response = await this.RegisterAsync("new@example.test", "Ann", "Observer");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var email = this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem();
        email.To.ShouldBe("new@example.test");
        email.Html.ShouldContain("/set-password#token=");

        var user = await this.QueryAsync(db => db.Users.SingleAsync(u => u.Email == "new@example.test"));
        user.EmailConfirmed.ShouldBeFalse();
        user.PasswordHash.ShouldBeNull();
        var profile = await this.QueryAsync(db => db.UserProfiles.SingleAsync(p => p.UserId == user.Id));
        profile.FullName.ShouldBe("Ann Observer");
    }

    [Fact]
    public async Task Register_with_an_existing_email_gives_the_same_response()
    {
        await this.CreateUserAsync("ann@example.test", "Ann", "Observer");

        var response = await this.RegisterAsync("ANN@example.test", "Mallory", "Other");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        (await response.Content.ReadAsStringAsync()).ShouldBeEmpty();
        var profile = await this.QueryAsync(db => db.UserProfiles.SingleAsync());
        profile.FirstName.ShouldBe("Ann");
        this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem().To.ShouldBe("ann@example.test");
    }

    [Fact]
    public async Task Register_cannot_claim_the_admin_email()
    {
        var usersBefore = await this.QueryAsync(db => db.Users.CountAsync());

        var response = await this.RegisterAsync("integration-admin@example.test");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
        (await this.QueryAsync(db => db.Users.CountAsync())).ShouldBe(usersBefore);
    }

    [Fact]
    public async Task Register_accepts_an_address_with_an_apostrophe()
    {
        var response = await this.RegisterAsync("o'brien@example.test");

        response.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var user = await this.QueryAsync(db => db.Users.SingleAsync(u => u.Email == "o'brien@example.test"));
        (await this.QueryAsync(db => db.UserProfiles.AnyAsync(p => p.UserId == user.Id))).ShouldBeTrue();
        this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem().To.ShouldBe("o'brien@example.test");
    }

    [Fact]
    public async Task A_failed_profile_save_leaves_no_account_behind()
    {
        using var scope = this.Factory.Services.CreateScope();
        // Built by hand to get past validation, which would reject the name before the database does.
        var handler = ActivatorUtilities.CreateInstance<RegisterCommandHandler>(scope.ServiceProvider);
        var command = new RegisterCommand(new string('a', 101), "Observer", "long@example.test");

        await Should.ThrowAsync<DbUpdateException>(() => handler.Handle(command, CancellationToken.None));

        (await this.QueryAsync(db => db.Users.AnyAsync(u => u.Email == "long@example.test"))).ShouldBeFalse();
    }

    [Fact]
    public async Task Registering_a_pending_address_again_takes_the_newer_name()
    {
        await this.RegisterAsync("new@example.test", "Ann", "Observer");

        await this.RegisterAsync("new@example.test", "Bea", "Watcher");

        var profile = await this.QueryAsync(db => db.UserProfiles.SingleAsync());
        profile.FullName.ShouldBe("Bea Watcher");
    }

    [Fact]
    public async Task Registering_a_lookalike_address_does_not_rename_a_pending_account()
    {
        await this.RegisterAsync("jose@example.test", "Jose", "Observer");

        await this.RegisterAsync("jos\u00e9@example.test", "Mallory", "Other");

        var profile = await this.QueryAsync(db => db.UserProfiles.SingleAsync());
        profile.FullName.ShouldBe("Jose Observer");
    }

    [Theory]
    [InlineData("", "Observer", "a@example.test")]
    [InlineData("Ann", "", "a@example.test")]
    [InlineData("Ann", "Observer", "not-an-email")]
    public async Task Register_rejects_incomplete_details(string firstName, string surname, string email)
    {
        var response = await this.RegisterAsync(email, firstName, surname);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Accounts_left_unconfirmed_for_30_days_are_purged()
    {
        await this.RegisterAsync("stale@example.test");
        this.Factory.Clock.UtcNow = this.Factory.Clock.UtcNow.AddDays(31);

        await this.RegisterAsync("fresh@example.test");

        var emails = await this.QueryAsync(db => db.Users.Select(u => u.Email!).ToListAsync());
        emails.ShouldNotContain("stale@example.test");
        emails.ShouldContain("fresh@example.test");
    }

    [Fact]
    public void Register_is_rate_limited()
    {
        var endpoint = this.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .SingleOrDefault(e => e.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == "Register");

        endpoint.ShouldNotBeNull();
        endpoint.Metadata.GetMetadata<EnableRateLimitingAttribute>()!.PolicyName.ShouldBe("account");
    }
}
