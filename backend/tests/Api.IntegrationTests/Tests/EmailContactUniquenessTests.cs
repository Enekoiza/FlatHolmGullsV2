namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// PairEmailWithNameAsync was a check-then-act with no unique constraint — two concurrent
/// submissions from a brand-new email could both pass the "does this exist?" check and insert
/// duplicate `email` rows, which several admin queries then papered over with GroupBy(...).First().
/// </summary>
public sealed class EmailContactUniquenessTests : IntegrationTestBase
{
    public EmailContactUniquenessTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Two_concurrent_submissions_from_a_new_email_produce_only_one_contact_row()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJEC001", "E01", "Orange"));
            return Task.CompletedTask;
        });

        var client = this.CreateClient();
        const string email = "new-observer@example.test";

        MultipartFormDataContent Build() => new()
        {
            { new StringContent("E01"), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(email), "Email" },
            { new StringContent("Jane Observer"), "ObserverName" },
        };

        var first = client.PostAsync("/sightings", Build());
        var second = client.PostAsync("/sightings", Build());
        var responses = await Task.WhenAll(first, second);

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var contactCount = await dbContext.EmailContacts.CountAsync(e => e.Address == email);
        contactCount.ShouldBe(1);
    }
}
