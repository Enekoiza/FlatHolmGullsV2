namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class SignedInSightingTests : IntegrationTestBase
{
    private const string Email = "ann@example.test";

    public SignedInSightingTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    private Task SeedBirdAsync() => this.SeedAsync(db =>
    {
        db.Birds.Add(SeedData.Bird("GJ1234", "J64", "Orange"));
        return Task.CompletedTask;
    });

    private static MultipartFormDataContent SingleForm(string? email, string? observerName, bool follow = false)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent("J64"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(follow.ToString()), "NotifyOnFutureSightings" },
        };
        AddIdentity(form, email, observerName);
        return form;
    }

    private static MultipartFormDataContent BatchForm(string? email, string? observerName)
    {
        var birds = new[]
        {
            new { colourRingCode = "J64", ringColour = "Orange", species = "HerringGull", status = "Alive" },
        };
        var form = new MultipartFormDataContent
        {
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(JsonSerializer.Serialize(birds)), "Birds" },
        };
        AddIdentity(form, email, observerName);
        return form;
    }

    private static void AddIdentity(MultipartFormDataContent form, string? email, string? observerName)
    {
        if (email is not null)
        {
            form.Add(new StringContent(email), "Email");
        }

        if (observerName is not null)
        {
            form.Add(new StringContent(observerName), "ObserverName");
        }
    }

    private async Task<T> QueryAsync<T>(Func<FlatHolmGullsDbContext, Task<T>> query)
    {
        using var scope = this.Factory.Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>());
    }

    [Theory]
    [InlineData("/sightings")]
    [InlineData("/sightings/batch")]
    public async Task A_signed_in_submission_uses_the_account_and_ignores_the_form_identity(string route)
    {
        await this.SeedBirdAsync();
        var userId = await this.CreateUserAsync(Email, "Ann", "Observer");
        await this.SeedAsync(db =>
        {
            db.EmailContacts.Add(new EmailContact { Address = Email, Name = "Old name" });
            return Task.CompletedTask;
        });
        var client = await this.SignInAsync(Email);

        var content = route == "/sightings"
            ? SingleForm("mallory@example.test", "Mallory")
            : BatchForm("mallory@example.test", "Mallory");
        var response = await client.PostAsync(route, content);

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        var spotlog = await this.QueryAsync(db => db.Spotlogs.SingleAsync());
        spotlog.Email.ShouldBe(Email);
        spotlog.UserId.ShouldBe(userId);
        var contact = await this.QueryAsync(db => db.EmailContacts.SingleAsync());
        contact.Name.ShouldBe("Ann Observer");
    }

    [Fact]
    public async Task Following_a_bird_again_reactivates_the_subscription()
    {
        await this.SeedBirdAsync();
        await this.SeedAsync(db =>
        {
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ1234", Email = Email, IsActive = false });
            return Task.CompletedTask;
        });
        var client = await this.CreateUserClientAsync(Email);

        await client.PostAsync("/sightings", SingleForm(null, null, follow: true));

        var subscription = await this.QueryAsync(db => db.RingSubscribers.SingleAsync());
        subscription.IsActive.ShouldBeTrue();
    }

    [Theory]
    [InlineData("/sightings")]
    [InlineData("/sightings/batch")]
    public async Task An_unusable_token_is_rejected_and_nothing_is_saved(string route)
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "expired-or-revoked");

        var content = route == "/sightings" ? SingleForm(Email, "Ann") : BatchForm(Email, "Ann");
        var response = await client.PostAsync(route, content);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await this.QueryAsync(db => db.Spotlogs.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task An_anonymous_submission_is_unchanged()
    {
        await this.SeedBirdAsync();
        await this.CreateUserAsync(Email);

        var response = await this.CreateClient().PostAsync("/sightings", SingleForm(Email, "Someone"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var spotlog = await this.QueryAsync(db => db.Spotlogs.SingleAsync());
        spotlog.Email.ShouldBe(Email);
        spotlog.UserId.ShouldBeNull();
    }

    [Fact]
    public async Task The_administrators_submission_keeps_what_the_form_says()
    {
        await this.SeedBirdAsync();
        var client = await this.CreateAuthenticatedClientAsync();

        await client.PostAsync("/sightings", SingleForm("visitor@example.test", "Visitor"));

        var spotlog = await this.QueryAsync(db => db.Spotlogs.SingleAsync());
        spotlog.Email.ShouldBe("visitor@example.test");
        spotlog.UserId.ShouldBeNull();
    }
}
