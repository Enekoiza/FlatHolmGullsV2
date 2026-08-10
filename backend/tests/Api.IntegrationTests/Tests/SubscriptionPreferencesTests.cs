namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Subscriptions;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class SubscriptionPreferencesTests : IntegrationTestBase
{
    public SubscriptionPreferencesTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task A_valid_token_returns_only_that_emails_subscriptions()
    {
        const string email = "me@example.test";
        const string token = "token-mine";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ0100", "F:M01", "Orange"));
            db.Birds.Add(SeedData.Bird("GJ0101", "F:M02", "Orange"));
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0100", Email = email, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0101", Email = email, IsActive = false, CreatedTs = this.Factory.Clock.UtcNow });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0100", Email = "someone-else@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = email, Token = token, CreatedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.GetFromJsonAsync<MySubscriptionsResponse>($"/subscriptions/{token}");

        response!.Email.ShouldBe(email);
        response.Subscriptions.Count.ShouldBe(2);
        response.Subscriptions.ShouldContain(s => s.Ring.Contains("M01") && s.IsActive);
        response.Subscriptions.ShouldContain(s => s.Ring.Contains("M02") && !s.IsActive);
    }

    [Fact]
    public async Task An_unknown_token_returns_404()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/subscriptions/does-not-exist");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("preference_token_not_found");
    }

    [Fact]
    public async Task Disabling_a_subscription_stops_future_sighting_emails_for_it()
    {
        const string email = "me@example.test";
        const string token = "token-disable";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ0102", "F:M03", "Orange"));
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0102", Email = email, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = email, Token = token, CreatedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();
        int subscriptionId;
        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            subscriptionId = await dbContext.RingSubscribers.Where(r => r.Email == email).Select(r => r.Id).SingleAsync();
        }

        var putResponse = await client.PutAsJsonAsync(
            $"/subscriptions/{token}",
            new UpdateMySubscriptionsRequest([new SubscriptionUpdate(subscriptionId, false)]));
        putResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var sightingResponse = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:M03", ringColour: "Orange"));
        sightingResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        this.Factory.EmailQueue.Enqueued.ShouldNotContain(m => m.To == email);
    }

    [Fact]
    public async Task Updating_a_subscription_id_that_belongs_to_a_different_email_does_nothing()
    {
        const string owner = "owner@example.test";
        const string attacker = "attacker@example.test";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ0103", "F:M04", "Orange"));
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0103", Email = owner, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = owner, Token = "token-owner", CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = attacker, Token = "token-attacker", CreatedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();
        int subscriptionId;
        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            subscriptionId = await dbContext.RingSubscribers.Where(r => r.Email == owner).Select(r => r.Id).SingleAsync();
        }

        var putResponse = await client.PutAsJsonAsync(
            "/subscriptions/token-attacker",
            new UpdateMySubscriptionsRequest([new SubscriptionUpdate(subscriptionId, false)]));
        putResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            var stillActive = await dbContext.RingSubscribers.Where(r => r.Id == subscriptionId).Select(r => r.IsActive).SingleAsync();
            stillActive.ShouldBeTrue();
        }
    }

    [Fact]
    public async Task A_body_with_a_duplicate_subscription_id_does_not_500()
    {
        const string email = "dup@example.test";
        const string token = "token-dup";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJ0104", "F:M05", "Orange"));
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJ0104", Email = email, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = email, Token = token, CreatedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();
        int subscriptionId;
        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            subscriptionId = await dbContext.RingSubscribers.Where(r => r.Email == email).Select(r => r.Id).SingleAsync();
        }

        // A repeated id used to throw ArgumentException from ToDictionary, surfacing as a 500 —
        // this endpoint is anonymous and entirely client-driven, so it must tolerate this.
        var putResponse = await client.PutAsJsonAsync(
            $"/subscriptions/{token}",
            new UpdateMySubscriptionsRequest([new SubscriptionUpdate(subscriptionId, true), new SubscriptionUpdate(subscriptionId, false)]));

        putResponse.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            var isActive = await dbContext.RingSubscribers.Where(r => r.Id == subscriptionId).Select(r => r.IsActive).SingleAsync();
            isActive.ShouldBeFalse();
        }
    }

    private static MultipartFormDataContent BuildForm(string colourRingCode, string ringColour, string? email = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(colourRingCode), "ColourRingCode" },
            { new StringContent(ringColour), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent("false"), "NotifyOnFutureSightings" },
        };

        if (email is not null)
        {
            form.Add(new StringContent(email), "Email");
        }

        return form;
    }
}
