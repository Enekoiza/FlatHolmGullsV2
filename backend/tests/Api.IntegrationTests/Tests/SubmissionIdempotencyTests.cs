namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Sightings.Submit;
using Domain.Entities;
using Domain.Enums;
using Infrastructure.Persistence;
using MediatR;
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
    private const string AdminRecipient = "active-admin@example.test";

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
            Enumerable.Range(0, 4).Select(_ => client.SendAsync(Request(key, withPhoto: true))));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
        (await this.CountPhotoRowsAsync()).ShouldBe(1);
        this.Factory.PhotoStorage.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Replaying_a_key_with_a_photo_stores_nothing_again_and_sends_no_email()
    {
        await this.SeedBirdAsync();
        await this.SeedAdminRecipientAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key, withPhoto: true));
        var emailsAfterFirst = this.Factory.EmailQueue.Enqueued.Count;
        emailsAfterFirst.ShouldBeGreaterThanOrEqualTo(1);

        var second = await client.SendAsync(Request(key, withPhoto: true));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());

        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.PhotoNames.ShouldBe(firstBody!.PhotoNames);
        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(emailsAfterFirst);
        (await this.CountPhotoRowsAsync()).ShouldBe(1);
        this.Factory.PhotoStorage.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Same_key_with_different_notes_is_rejected()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        var second = await client.SendAsync(Request(key, notes: "changed"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe((HttpStatusCode)422, await second.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(second)).ShouldBe("idempotency_key_reused");
        (await this.CountSpotlogsAsync()).ShouldBe(1);

        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await db.Spotlogs.SingleAsync()).Notes.ShouldBeNull();
    }

    [Fact]
    public async Task Same_key_for_a_different_ring_is_rejected()
    {
        await this.SeedBirdAsync();
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird("GJIDEMP65", "F:J65", "Orange"));
            return Task.CompletedTask;
        });
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        var second = await client.SendAsync(Request(key, colourRingCode: "F:J65"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe((HttpStatusCode)422, await second.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(second)).ShouldBe("idempotency_key_reused");
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Same_key_with_an_extra_photo_is_rejected()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        var second = await client.SendAsync(Request(key, withPhoto: true));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe((HttpStatusCode)422, await second.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(second)).ShouldBe("idempotency_key_reused");
        (await this.CountSpotlogsAsync()).ShouldBe(1);
        this.Factory.PhotoStorage.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Same_key_with_coordinates_that_round_to_the_stored_value_is_a_replay()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key, latitude: "51.38"));
        var second = await client.SendAsync(Request(key, latitude: "51.3800004"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());

        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody!.SpotId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Notifications_survive_a_client_that_disconnects_after_the_sighting_is_saved()
    {
        const string observer = "observer@example.test";
        const string follower = "follower@example.test";
        await this.SeedBirdAsync();
        await this.SeedAdminRecipientAsync();
        await this.SeedAsync(db =>
        {
            db.RingSubscribers.Add(new RingSubscriber
            {
                MetalRing = "GJIDEMP64",
                Email = follower,
                IsActive = true,
                CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });

        // The first email is only enqueued once the sighting is committed, so cancelling there
        // reproduces a client hanging up while the follow-up work is still running.
        using var cts = new CancellationTokenSource();
        this.Factory.EmailQueue.BeforeEnqueue = cts.Cancel;
        var command = new SubmitSightingCommand(
            Ring, "Orange", SightingStatus.Alive, GullSpecies.HerringGull, new DateOnly(2026, 1, 10),
            51.38m, -3.12m, "Sam", observer, null, true, [], Guid.NewGuid());

        using (var scope = this.Factory.Services.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await Should.NotThrowAsync(() => sender.Send(command, cts.Token));
        }

        cts.IsCancellationRequested.ShouldBeTrue();
        var toAddresses = this.Factory.EmailQueue.Enqueued.Select(m => m.To).ToList();
        toAddresses.ShouldContain(AdminRecipient);
        toAddresses.ShouldContain(follower);

        using var assertScope = this.Factory.Services.CreateScope();
        var dbContext = assertScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.RingSubscribers.AnyAsync(r => r.MetalRing == "GJIDEMP64" && r.Email == observer))
            .ShouldBeTrue();
        (await dbContext.EmailContacts.AnyAsync(c => c.Address == observer)).ShouldBeTrue();
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    private static HttpRequestMessage Request(
        string? idempotencyKey,
        string colourRingCode = Ring,
        string latitude = "51.38",
        string? notes = null,
        bool withPhoto = false)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(colourRingCode), "ColourRingCode" },
            { new StringContent("Orange"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent("2026-01-10"), "Date" },
            { new StringContent(latitude), "Latitude" },
            { new StringContent("-3.12"), "Longitude" },
        };

        if (notes is not null)
        {
            form.Add(new StringContent(notes), "Notes");
        }

        if (withPhoto)
        {
            form.Add(JpegContent(), "Photos", "photo.jpg");
        }

        var message = new HttpRequestMessage(HttpMethod.Post, "/sightings") { Content = form };

        if (idempotencyKey is not null)
        {
            message.Headers.Add("Idempotency-Key", idempotencyKey);
        }

        return message;
    }

    private static readonly byte[] ValidJpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private static ByteArrayContent JpegContent()
    {
        var content = new ByteArrayContent(ValidJpegBytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        return content;
    }

    private static async Task<string?> ProblemCodeAsync(HttpResponseMessage response)
    {
        using var document = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return document.RootElement.GetProperty("code").GetString();
    }

    private Task SeedAdminRecipientAsync() =>
        this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = AdminRecipient, IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });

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

    private async Task<int> CountPhotoRowsAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Photos.CountAsync();
    }
}
