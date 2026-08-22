namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// Deleting an observer must remove the address everywhere it is retained — the contact row,
/// their ring subscriptions (so they stop receiving notification emails), and the address on
/// their past sightings — not just the display name in the admin list.
/// </summary>
public sealed class DeleteObserverTests : IntegrationTestBase
{
    public DeleteObserverTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Deleting_an_observer_removes_their_subscriptions_and_clears_their_email_from_past_sightings()
    {
        const string email = "observer@example.test";

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJDEL1", "DEL1", "Orange"));
            await db.SaveChangesAsync();

            db.EmailContacts.Add(new EmailContact { Address = email, Name = "Jane Observer" });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJDEL1", Email = email, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.Spotlogs.Add(SeedData.Sighting("GJDEL1", email: email));
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/observers/{Uri.EscapeDataString(email)}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();

        (await dbContext.EmailContacts.AnyAsync(e => e.Address == email)).ShouldBeFalse();
        (await dbContext.RingSubscribers.AnyAsync(r => r.Email == email)).ShouldBeFalse();
        (await dbContext.Spotlogs.AnyAsync(s => s.Email == email)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_an_observer_also_removes_their_unsubscribe_preference_token()
    {
        const string email = "tokenholder@example.test";

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird("GJDEL2", "DEL2", "Orange"));
            await db.SaveChangesAsync();

            db.EmailContacts.Add(new EmailContact { Address = email, Name = "Token Holder" });
            db.RingSubscribers.Add(new RingSubscriber { MetalRing = "GJDEL2", Email = email, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow });
            db.EmailPreferenceTokens.Add(new EmailPreferenceToken { Email = email, Token = "some-token", CreatedTs = this.Factory.Clock.UtcNow });
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/observers/{Uri.EscapeDataString(email)}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.EmailPreferenceTokens.AnyAsync(t => t.Email == email)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_an_observer_that_does_not_exist_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/admin/observers/nobody@example.test");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
