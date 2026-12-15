namespace Api.IntegrationTests.Tests;

using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Endpoints;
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

    [Fact]
    public async Task Fingerprint_is_stored_only_for_keyed_submissions()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();

        (await client.SendAsync(Request(Guid.NewGuid().ToString()))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await this.GetSpotlogAsync()).SubmissionFingerprint.ShouldNotBeNull().ShouldMatch("^v1:[0-9a-f]{64}$");

        await this.Factory.ResetAsync();
        await this.SeedBirdAsync();

        (await client.SendAsync(Request(null))).StatusCode.ShouldBe(HttpStatusCode.Created);
        (await this.GetSpotlogAsync()).SubmissionFingerprint.ShouldBeNull();
    }

    [Fact]
    public async Task Retry_after_an_admin_edits_the_spotlog_is_a_replay()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();

        var admin = await this.CreateAuthenticatedClientAsync();
        var editedTs = new DateTime(2026, 1, 10, 14, 30, 0, DateTimeKind.Utc);
        var edit = new UpdateSpotlogRequest(
            Ts: editedTs,
            SubmissionTs: this.Factory.Clock.UtcNow,
            Latitude: 51.4m,
            Longitude: -3.15m,
            Email: "changed@example.test",
            GridRef: null,
            PlaceName: "Elsewhere",
            Age: null,
            Notes: string.Empty,
            IsAlive: false);
        var update = await admin.PutAsJsonAsync($"/admin/spotlogs/{firstBody!.SpotId}", edit);
        update.StatusCode.ShouldBe(HttpStatusCode.OK, await update.Content.ReadAsStringAsync());

        var second = await client.SendAsync(Request(key));

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody.SpotId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);

        var spotlog = await this.GetSpotlogAsync();
        spotlog.Ts.ShouldBe(editedTs);
        spotlog.Latitude.ShouldBe(51.4m);
        spotlog.Longitude.ShouldBe(-3.15m);
        spotlog.Email.ShouldBe("changed@example.test");
        spotlog.Notes.ShouldBe(string.Empty);
        spotlog.IsAlive.ShouldBeFalse();
    }

    [Fact]
    public async Task Retry_after_an_admin_removes_a_photo_is_a_replay()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key, withPhoto: true));
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();

        await this.SeedAsync(async db => db.Photos.Remove(await db.Photos.SingleAsync()));

        var second = await client.SendAsync(Request(key, withPhoto: true));

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody!.SpotId);
        secondBody.PhotoNames.ShouldBeEmpty();
        (await this.CountSpotlogsAsync()).ShouldBe(1);
        (await this.CountPhotoRowsAsync()).ShouldBe(0);
        this.Factory.PhotoStorage.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Retry_after_an_admin_changes_the_birds_colour_ring_is_a_replay()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key));
        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();

        await this.SeedAsync(async db =>
        {
            var bird = await db.Birds.SingleAsync(b => b.MetalRing == "GJIDEMP64");
            bird.ColourRingCode = "F:J99";
            bird.ColourRingColour = "Blue";
        });

        var second = await client.SendAsync(Request(key));

        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody!.SpotId);
        secondBody.PublicId.ShouldBe(firstBody.PublicId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Retry_with_a_different_case_or_prefix_of_the_same_ring_is_a_replay()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();

        var first = await client.SendAsync(Request(key, colourRingCode: "F:J64"));
        var second = await client.SendAsync(Request(key, colourRingCode: "j64"));

        first.StatusCode.ShouldBe(HttpStatusCode.Created, await first.Content.ReadAsStringAsync());
        second.StatusCode.ShouldBe(HttpStatusCode.Created, await second.Content.ReadAsStringAsync());

        var firstBody = await first.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        var secondBody = await second.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        secondBody!.SpotId.ShouldBe(firstBody!.SpotId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Legacy_keyed_row_without_a_fingerprint_replays()
    {
        await this.SeedBirdAsync();
        var key = Guid.NewGuid();
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            spot.SubmissionFingerprint = null;
            spot.Notes = "legacy";
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });
        var client = this.CreateClient();

        var response = await client.SendAsync(Request(key.ToString(), notes: "different", withPhoto: true));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        body!.SpotId.ShouldBe(spotId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public void Fingerprint_distinguishes_null_from_text_and_cannot_be_forged_with_delimiters()
    {
        var command = new SubmitSightingCommand(
            Ring, "Orange", SightingStatus.Alive, GullSpecies.HerringGull, new DateOnly(2026, 1, 10),
            51.38m, -3.12m, "Sam", "observer@example.test", null, false, [], Guid.NewGuid());
        var fingerprint = SubmissionFingerprint.Compute(command);

        SubmissionFingerprint.Compute(command with { Notes = "null" }).ShouldNotBe(fingerprint);
        SubmissionFingerprint.Compute(command with { Notes = "a\",\"b" })
            .ShouldNotBe(SubmissionFingerprint.Compute(command with { Notes = "a" }));
        SubmissionFingerprint.Compute(command with { Email = "OBSERVER@Example.Test" }).ShouldBe(fingerprint);
        SubmissionFingerprint.Compute(command with { Latitude = 51.380000m }).ShouldBe(fingerprint);

        var originalCulture = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            SubmissionFingerprint.Compute(command).ShouldBe(fingerprint);
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [Fact]
    public void Fingerprint_comparison_uses_the_stored_version()
    {
        var command = new SubmitSightingCommand(
            Ring, "Orange", SightingStatus.Alive, GullSpecies.HerringGull, new DateOnly(2026, 1, 10),
            51.38m, -3.12m, "Sam", "observer@example.test", null, false, [], Guid.NewGuid());
        var changed = command with { Notes = "x" };

        SubmissionFingerprint.Contradicts(null, command).ShouldBeFalse();
        SubmissionFingerprint.Contradicts(SubmissionFingerprint.Compute(command), command).ShouldBeFalse();
        SubmissionFingerprint.Contradicts(SubmissionFingerprint.Compute(changed), command).ShouldBeTrue();
        SubmissionFingerprint.Contradicts("v9:" + new string('0', 64), command).ShouldBeFalse();
        SubmissionFingerprint.Contradicts(new string('0', 64), command).ShouldBeFalse();
    }

    [Fact]
    public async Task A_fingerprint_with_an_unknown_version_replays()
    {
        await this.SeedBirdAsync();
        var key = Guid.NewGuid();
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            spot.SubmissionFingerprint = "v9:" + new string('a', 64);
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });
        var client = this.CreateClient();

        var response = await client.SendAsync(Request(key.ToString(), notes: "different", withPhoto: true));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var body = await response.Content.ReadFromJsonAsync<SubmitSightingResponse>();
        body!.SpotId.ShouldBe(spotId);
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task Retry_after_an_admin_deletes_the_sighting_is_rejected()
    {
        await this.SeedBirdAsync();
        await this.SeedAdminRecipientAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();
        await this.SubmitAndDeleteAsync(client, key);
        var emailsAfterDeletion = this.Factory.EmailQueue.Enqueued.Count;

        var retry = await client.SendAsync(Request(key, withPhoto: true));

        retry.StatusCode.ShouldBe((HttpStatusCode)422, await retry.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(retry)).ShouldBe("submission_deleted");
        (await retry.Content.ReadAsStringAsync()).ShouldContain("This sighting was removed by an administrator.");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
        (await this.CountPhotoRowsAsync()).ShouldBe(0);
        this.Factory.PhotoStorage.Count.ShouldBe(0);
        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(emailsAfterDeletion);
    }

    [Fact]
    public async Task Retry_with_different_details_after_deletion_is_rejected_as_deleted()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid().ToString();
        await this.SubmitAndDeleteAsync(client, key);

        var retry = await client.SendAsync(Request(key, notes: "changed"));

        retry.StatusCode.ShouldBe((HttpStatusCode)422, await retry.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(retry)).ShouldBe("submission_deleted");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    [Fact]
    public async Task Deleting_a_sighting_does_not_block_other_keys()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        await this.SubmitAndDeleteAsync(client, Guid.NewGuid().ToString());
        await this.SubmitAndDeleteAsync(client, idempotencyKey: null);

        var response = await client.SendAsync(Request(Guid.NewGuid().ToString()));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task A_deletion_during_processing_still_rejects_the_retry()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid();

        // The lookup runs after the first check and before the insert, which is where a deletion
        // can slip in while a retry is still being processed.
        this.Factory.Geocoder.BeforeReturn = () => this.SeedAsync(db =>
        {
            db.DeletedSubmissions.Add(
                new DeletedSubmission { SubmissionId = key, DeletedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });

        var response = await client.SendAsync(Request(key.ToString(), withPhoto: true));

        response.StatusCode.ShouldBe((HttpStatusCode)422, await response.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(response)).ShouldBe("submission_deleted");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
        (await this.CountPhotoRowsAsync()).ShouldBe(0);
        this.Factory.PhotoStorage.Count.ShouldBe(0);
    }

    [Fact]
    public async Task A_failed_cleanup_of_surplus_photos_does_not_hide_the_winning_sighting()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid();

        this.Factory.Geocoder.BeforeReturn = () => this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
        });
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await client.SendAsync(Request(key.ToString(), withPhoto: true));

        response.IsSuccessStatusCode.ShouldBeTrue(await response.Content.ReadAsStringAsync());
        (await this.CountSpotlogsAsync()).ShouldBe(1);
    }

    [Fact]
    public async Task A_deletion_during_the_duplicate_key_recovery_is_reported_as_deleted()
    {
        await this.SeedBirdAsync();
        var client = this.CreateClient();
        var key = Guid.NewGuid();
        var spotId = 0;

        // The winner commits after this request's first check, so its insert hits the unique key.
        this.Factory.Geocoder.BeforeReturn = () => this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        // Photo cleanup runs between the failed insert and the lookup of the winner's sighting.
        this.Factory.PhotoStorage.BeforeDelete = async () =>
        {
            this.Factory.PhotoStorage.BeforeDelete = null;
            var admin = await this.CreateAuthenticatedClientAsync();
            var deleted = await admin.DeleteAsync($"/admin/spotlogs/{spotId}");
            deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        };

        var response = await client.SendAsync(Request(key.ToString(), withPhoto: true));

        response.StatusCode.ShouldBe((HttpStatusCode)422, await response.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(response)).ShouldBe("submission_deleted");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
        (await this.CountPhotoRowsAsync()).ShouldBe(0);
        this.Factory.PhotoStorage.Count.ShouldBe(0);

        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await db.DeletedSubmissions.AnyAsync(d => d.SubmissionId == key)).ShouldBeTrue();
    }

    [Fact]
    public async Task Admin_delete_waits_for_a_submission_holding_the_bird_lock()
    {
        await this.SeedBirdAsync();
        var key = Guid.NewGuid();
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        // Signed in before the lock is taken, so only the delete itself is timed against it.
        var admin = await this.CreateAuthenticatedClientAsync();
        Task<HttpResponseMessage>? deleteTask = null;

        using (var lockScope = this.Factory.Services.CreateScope())
        {
            var lockDb = lockScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
            await lockDb.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                // Stands in for a submission that is between its tombstone check and its commit.
                await using var transaction = await lockDb.Database.BeginTransactionAsync();
                await lockDb.LockBirdForUpdateAsync("GJIDEMP64", CancellationToken.None);

                deleteTask = admin.DeleteAsync($"/admin/spotlogs/{spotId}");
                var finished = await Task.WhenAny(deleteTask, Task.Delay(TimeSpan.FromSeconds(2)));
                finished.ShouldNotBe(deleteTask);

                using (var readScope = this.Factory.Services.CreateScope())
                {
                    var readDb = readScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
                    (await readDb.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeTrue();
                }

                await transaction.RollbackAsync();
            });
        }

        var response = await deleteTask!;

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await db.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
        (await db.DeletedSubmissions.AnyAsync(d => d.SubmissionId == key)).ShouldBeTrue();
    }

    [Fact]
    public async Task Deleting_a_sighting_whose_key_is_already_tombstoned_succeeds()
    {
        await this.SeedBirdAsync();
        var key = Guid.NewGuid();
        var firstDeletion = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var spotId = 0;

        // The state left when a retry recreates a sighting while an admin is deleting it.
        await this.SeedAsync(async db =>
        {
            db.DeletedSubmissions.Add(new DeletedSubmission { SubmissionId = key, DeletedTs = firstDeletion });
            var spot = SeedData.Sighting("GJIDEMP64");
            spot.SubmissionId = key;
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });
        var admin = await this.CreateAuthenticatedClientAsync();

        var deleted = await admin.DeleteAsync($"/admin/spotlogs/{spotId}");

        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent, await deleted.Content.ReadAsStringAsync());
        (await this.CountSpotlogsAsync()).ShouldBe(0);

        using (var scope = this.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
            var tombstone = await db.DeletedSubmissions.AsNoTracking().SingleAsync(d => d.SubmissionId == key);
            tombstone.DeletedTs.ShouldBe(firstDeletion);
        }

        var retry = await this.CreateClient().SendAsync(Request(key.ToString()));

        retry.StatusCode.ShouldBe((HttpStatusCode)422, await retry.Content.ReadAsStringAsync());
        (await ProblemCodeAsync(retry)).ShouldBe("submission_deleted");
        (await this.CountSpotlogsAsync()).ShouldBe(0);
    }

    private async Task SubmitAndDeleteAsync(HttpClient client, string? idempotencyKey)
    {
        var submitted = await client.SendAsync(Request(idempotencyKey, withPhoto: true));
        submitted.StatusCode.ShouldBe(HttpStatusCode.Created, await submitted.Content.ReadAsStringAsync());
        var body = await submitted.Content.ReadFromJsonAsync<SubmitSightingResponse>();

        var admin = await this.CreateAuthenticatedClientAsync();
        var deleted = await admin.DeleteAsync($"/admin/spotlogs/{body!.SpotId}");
        deleted.IsSuccessStatusCode.ShouldBeTrue(await deleted.Content.ReadAsStringAsync());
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

    private async Task<Spotlog> GetSpotlogAsync()
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Spotlogs.AsNoTracking().SingleAsync();
    }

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
