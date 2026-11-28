namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Sightings.Submit;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// A client that retries a submission whose response it never received must not create a second
/// sighting: the Idempotency-Key header makes the retry return the original result.
/// </summary>
public sealed class SubmissionIdempotencyTests : IntegrationTestBase
{
    private const string Ring = "F:J64";

    public SubmissionIdempotencyTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Same_key_twice_records_one_sighting_and_returns_the_same_result()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        var second = await client.SendAsync(Request(key));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());

        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody!.SpotId);
        secondBody.PublicId.ShouldBe(firstBody.PublicId);

        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Different_keys_record_separate_sightings()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();

        var first = await client.SendAsync(Request(Guid.NewGuid().ToString()));
        var second = await client.SendAsync(Request(Guid.NewGuid().ToString()));

        first.StatusCode.ShouldBe(HttpStatusCode.Created);
        second.StatusCode.ShouldBe(HttpStatusCode.Created);
        (await this.CountSpotlogsAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task Without_a_key_every_request_is_recorded_as_before()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();

        await client.SendAsync(Request(null));
        await client.SendAsync(Request(null));

        (await this.CountSpotlogsAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task A_key_that_is_not_a_guid_is_rejected()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();

        var response = await client.SendAsync(Request("not-a-guid"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await response.Content.ReadAsStringAsync());
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Concurrent_requests_with_the_same_key_record_one_sighting()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var responses = await Task.WhenAll(
            Enumerable.Range(0, 4).Select(_ => client.SendAsync(Request(key))));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    private static HttpRequestMessage Request(string? idempotencyKey)
    {
        var message = new HttpRequestMessage(HttpMethod.Post, "/sightings")
        {
            Content = new MultipartFormDataContent
            {
                { new StringContent(Ring), "ColourRingCode" },
                { new StringContent("Orange"), "RingColour" },
                { new StringContent("Alive"), "Status" },
                { new StringContent("HerringGull"), "Species" },
                { new StringContent("2026-01-10"), "Date" },
                { new StringContent("51.38"), "Latitude" },
                { new StringContent("-3.12"), "Longitude" },
            },
        };

        if (idempotencyKey is not null)
        {
            message.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return message;
    }

    private Task SeedBirdAsync() =>
        this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJIDEMP64", Ring, "Orange"));
            return Task.CompletedTask;
        });

    private async Task<int> CountSpotlogsAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Spotlogs.CountAsync();
    }
}
