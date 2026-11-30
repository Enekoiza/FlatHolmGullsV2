namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.IntegrationTests.Fakes;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class SubmitSightingBatchTests : IntegrationTestBase
{
    private static readonly byte[] ValidJpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private static int lastClientAddress;

    public SubmitSightingBatchTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Batch_saves_every_bird_with_shared_details()
    {
        await this.SeedBirdAsync("GB0001", "F:A01");
        await this.SeedBirdAsync("GB0002", "F:A02");
        var client = this.CreateBatchClient();

        var results = await PostBatchAsync(
            client,
            BuildForm([Gull("F:A01", notes: "Feeding"), Gull("F:A02", status: "Dead")], email: "observer@example.test"));

        results.Select(r => r.Index).ShouldBe([0, 1]);
        results.ShouldAllBe(r => r.Saved && r.SpotId != null && !string.IsNullOrEmpty(r.PublicId));

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var stored = await dbContext.Spotlogs.OrderBy(s => s.MetalRing).ToListAsync();
        stored.Select(s => s.MetalRing).ShouldBe(["GB0001", "GB0002"]);
        stored.ShouldAllBe(s => s.Ts == new DateTime(2026, 1, 10) && s.Latitude == 51.38m && s.Longitude == -3.13m);
        stored.ShouldAllBe(s => s.Email == "observer@example.test");
        stored[0].Notes.ShouldBe("Feeding");
        stored[0].IsAlive.ShouldBeTrue();
        stored[1].IsAlive.ShouldBeFalse();
    }

    [Fact]
    public async Task Batch_geocodes_the_location_once()
    {
        await this.SeedBirdAsync("GB0003", "F:A03");
        await this.SeedBirdAsync("GB0004", "F:A04");
        await this.SeedBirdAsync("GB0005", "F:A05");
        var client = this.CreateBatchClient();

        await PostBatchAsync(client, BuildForm([Gull("F:A03"), Gull("F:A04"), Gull("F:A05")]));

        this.Factory.Geocoder.CallCount.ShouldBe(1);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var places = await dbContext.Spotlogs.Select(s => s.PlaceName).ToListAsync();
        places.Count.ShouldBe(3);
        places.ShouldAllBe(p => p == FakeReverseGeocoder.PlaceName);
    }

    [Fact]
    public async Task Failed_bird_does_not_block_the_others()
    {
        await this.SeedBirdAsync("GB0006", "F:A06");
        await this.SeedBirdAsync("GB0007", "F:A07");
        var client = this.CreateBatchClient();

        var results = await PostBatchAsync(client, BuildForm([Gull("F:A06"), Gull("F:X99"), Gull("F:A07")]));

        results.Select(r => r.Saved).ShouldBe([true, false, true]);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.CountAsync()).ShouldBe(2);
    }

    [Fact]
    public async Task Each_failed_bird_returns_its_code_and_message()
    {
        await this.SeedBirdAsync("GB0008", "F:A08");
        await this.SeedBirdAsync("GB0009", "F:A09", alive: false);
        await this.SeedBirdAsync("GB0010", "F:A10");
        this.Factory.PhotoStorage.FailOnCall = 1;
        var client = this.CreateBatchClient();
        var form = BuildForm(
            [
                Gull("F:A10"),
                Gull("F:X99"),
                Gull("F:A08", species: "LesserBlackBackedGull"),
                Gull("F:A09"),
                Gull("nonsense"),
                Gull("F:A08", species: "Pigeon"),
            ]);
        AddPhoto(form, birdIndex: 0);

        var results = await PostBatchAsync(client, form);

        results.ShouldAllBe(r => !r.Saved && r.SpotId == null);
        results[0].Code.ShouldBe("unexpected_error");
        results[0].Message.ShouldBe("This gull could not be saved because of a server problem. Please try again.");
        results[1].Code.ShouldBe("colour_ring_not_found");
        results[1].Message.ShouldBe("No Orange ring with code F:X99 was found. Check the code and the ring colour.");
        results[2].Code.ShouldBe("species_mismatch");
        results[2].Message.ShouldBe(
            "Ring F:A08 belongs to a Herring Gull, not a Lesser Black-backed Gull. Change the species.");
        results[3].Code.ShouldBe("bird_marked_dead");
        results[3].Message.ShouldBe("Ring F:A09 is recorded as dead, so it cannot be reported as alive.");
        results[4].Code.ShouldBe("validation_failed");
        results[4].Message.ShouldBe("The format of the Colour Ring Code is not correct.");
        results[4].Errors!.ShouldContainKey("ColourRingCode");
        results[5].Code.ShouldBe("validation_failed");
        results[5].Message.ShouldBe("Please select a valid species.");
        results[5].Errors!.ShouldContainKey("Species");
    }

    [Fact]
    public async Task Photos_are_attached_to_their_own_bird()
    {
        await this.SeedBirdAsync("GB0011", "F:A11");
        await this.SeedBirdAsync("GB0012", "F:A12");
        var client = this.CreateBatchClient();
        var form = BuildForm([Gull("F:A11"), Gull("F:A12")]);
        AddPhoto(form, birdIndex: 1);
        AddPhoto(form, birdIndex: 1);
        AddPhoto(form, birdIndex: 0);

        var results = await PostBatchAsync(client, form);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var photos = await dbContext.Photos.ToListAsync();
        photos.Count(p => p.SpotId == results[0].SpotId && p.MetalRing == "GB0011").ShouldBe(1);
        photos.Count(p => p.SpotId == results[1].SpotId && p.MetalRing == "GB0012").ShouldBe(2);
    }

    [Fact]
    public async Task Resending_a_batch_creates_no_duplicates()
    {
        await this.SeedBirdAsync("GB0013", "F:A13");
        await this.SeedBirdAsync("GB0014", "F:A14");
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "admin@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateBatchClient();
        object[] birds = [Gull("F:A13", submissionId: Guid.NewGuid()), Gull("F:A14", submissionId: Guid.NewGuid())];

        MultipartFormDataContent Form()
        {
            var form = BuildForm(birds);
            AddPhoto(form, birdIndex: 0);
            return form;
        }

        var first = await PostBatchAsync(client, Form());
        var second = await PostBatchAsync(client, Form());

        second.Select(r => r.SpotId).ShouldBe(first.Select(r => r.SpotId));
        second.ShouldAllBe(r => r.Saved);
        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(2);
        this.Factory.Geocoder.CallCount.ShouldBe(1);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.CountAsync()).ShouldBe(2);
        (await dbContext.Photos.CountAsync()).ShouldBe(1);
    }

    [Theory]
    [InlineData(0, "Add at least one gull.")]
    [InlineData(51, "You can submit at most 50 gulls at a time.")]
    public async Task Rejects_more_than_50_birds(int count, string message)
    {
        await this.SeedBirdAsync("GB0015", "F:A15");
        var client = this.CreateBatchClient();

        var response = await client.PostAsync("/sightings/batch", BuildForm(Copies("F:A15", count)));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain(message);
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Theory]
    [InlineData("2999-01-01", "51.38", null, "Date")]
    [InlineData("2026-01-10", "120", null, "Latitude")]
    [InlineData("2026-01-10", "51.38", "not-an-email", "Email")]
    public async Task Rejects_invalid_shared_details(string date, string latitude, string? email, string field)
    {
        await this.SeedBirdAsync("GB0016", "F:A16");
        var client = this.CreateBatchClient();

        var response = await client.PostAsync(
            "/sightings/batch", BuildForm([Gull("F:A16")], date: date, latitude: latitude, email: email));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorFieldsOf(response)).ShouldBe([field]);
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Rejects_duplicate_submission_ids()
    {
        await this.SeedBirdAsync("GB0017", "F:A17");
        await this.SeedBirdAsync("GB0018", "F:A18");
        var client = this.CreateBatchClient();
        var id = Guid.NewGuid();

        var response = await client.PostAsync(
            "/sightings/batch", BuildForm([Gull("F:A17", submissionId: id), Gull("F:A18", submissionId: id)]));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Rejects_a_batch_over_the_total_size()
    {
        await this.SeedBirdAsync("GB0019", "F:A19");
        var client = this.CreateBatchClient();
        var form = BuildForm(Copies("F:A19", 4));
        var photo = new byte[1900];
        ValidJpegBytes.CopyTo(photo, 0);
        for (var i = 0; i < 12; i++)
        {
            AddPhoto(form, birdIndex: i % 4, bytes: photo);
        }

        var response = await client.PostAsync("/sightings/batch", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ErrorFieldsOf(response)).ShouldBe(["Photos"]);
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Oversized_photo_fails_only_its_bird()
    {
        await this.SeedBirdAsync("GB0020", "F:A20");
        await this.SeedBirdAsync("GB0021", "F:A21");
        var client = this.CreateBatchClient();
        var form = BuildForm([Gull("F:A20"), Gull("F:A21")]);
        var oversized = new byte[2001];
        ValidJpegBytes.CopyTo(oversized, 0);
        AddPhoto(form, birdIndex: 0, bytes: oversized);

        var results = await PostBatchAsync(client, form);

        results.Select(r => r.Saved).ShouldBe([false, true]);
        results[0].Errors!.ShouldContainKey("Photos");
    }

    [Fact]
    public async Task Accepts_100_sightings_per_minute_from_one_ip()
    {
        var client = this.CreateBatchClient();

        var first = await PostBatchAsync(client, BuildForm(Copies("F:X99", 50)));
        var second = await PostBatchAsync(client, BuildForm(Copies("F:X99", 50)));

        first.Count.ShouldBe(50);
        second.Count.ShouldBe(50);
    }

    [Fact]
    public async Task Rejects_the_whole_batch_that_exceeds_the_sighting_limit()
    {
        await this.SeedBirdAsync("GB0022", "F:A22");
        var client = this.CreateBatchClient();
        await PostBatchAsync(client, BuildForm(Copies("F:X99", 50)));
        await PostBatchAsync(client, BuildForm(Copies("F:X99", 49)));

        var response = await client.PostAsync("/sightings/batch", BuildForm(Copies("F:A22", 2)));

        response.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await response.Content.ReadAsStringAsync()).ShouldContain(
            "You can submit up to 100 gulls per minute. Please wait a minute and try again.");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Sighting_limit_is_counted_per_ip()
    {
        var busy = this.CreateBatchClient();
        await PostBatchAsync(busy, BuildForm(Copies("F:X99", 50)));
        await PostBatchAsync(busy, BuildForm(Copies("F:X99", 50)));

        var rejected = await busy.PostAsync("/sightings/batch", BuildForm(Copies("F:X99", 1)));
        var other = await PostBatchAsync(this.CreateBatchClient(), BuildForm(Copies("F:X99", 1)));

        rejected.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        other.Count.ShouldBe(1);
    }

    private static object[] Copies(string colourRingCode, int count) =>
        Enumerable.Range(0, count).Select(_ => Gull(colourRingCode)).ToArray();

    private static async Task<IEnumerable<string>> ErrorFieldsOf(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        return body.RootElement.GetProperty("errors").EnumerateObject().Select(p => p.Name).ToList();
    }

    private async Task<int> CountSpotlogsAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>().Spotlogs.CountAsync();
    }

    // Each test posts from its own address, so one test never spends another's rate limit.
    private HttpClient CreateBatchClient()
    {
        var client = this.CreateClient();
        var address = Interlocked.Increment(ref lastClientAddress);
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{address}, 127.0.0.1");
        return client;
    }

    private async Task SeedBirdAsync(string metalRing, string colourRingCode, bool alive = true) =>
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, colourRingCode, "Orange", "Herring Gull", alive));
            return Task.CompletedTask;
        });

    private static object Gull(
        string colourRingCode,
        string species = "HerringGull",
        string status = "Alive",
        string? notes = null,
        Guid? submissionId = null) =>
        new { submissionId, colourRingCode, ringColour = "Orange", species, status, notes };

    private static MultipartFormDataContent BuildForm(
        IReadOnlyList<object> birds,
        string date = "2026-01-10",
        string latitude = "51.38",
        string? email = null)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(date), "Date" },
            { new StringContent(latitude), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(JsonSerializer.Serialize(birds)), "Birds" },
        };

        if (email is not null)
        {
            form.Add(new StringContent(email), "Email");
        }

        return form;
    }

    private static void AddPhoto(MultipartFormDataContent form, int birdIndex, byte[]? bytes = null)
    {
        var content = new ByteArrayContent(bytes ?? ValidJpegBytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        form.Add(content, $"Photos[{birdIndex}]", "gull.jpg");
    }

    private static async Task<IReadOnlyList<BirdResult>> PostBatchAsync(HttpClient client, MultipartFormDataContent form)
    {
        var response = await client.PostAsync("/sightings/batch", form);

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<BatchBody>();
        return body!.Results;
    }

    private sealed record BatchBody(List<BirdResult> Results);

    private sealed record BirdResult(
        int Index,
        bool Saved,
        int? SpotId,
        string? PublicId,
        string? Code,
        string? Message,
        Dictionary<string, string[]>? Errors);
}
