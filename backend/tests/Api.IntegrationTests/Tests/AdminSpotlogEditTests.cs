namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Abstractions;
using Application.Features.Admin.Spotlogs;
using Domain.Entities;
using Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// The admin Data Manipulation tab lets an admin correct or remove a bird's individual sighting
/// rows (spotlog), separate from the bird's own biological record — see AdminBirdEditTests for
/// that half of the flow.
/// </summary>
public sealed class AdminSpotlogEditTests : IntegrationTestBase
{
    public AdminSpotlogEditTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Listing_a_birds_spotlogs_returns_them_most_recent_first_with_photo_counts()
    {
        var older = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var spotIds = new int[2];
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS001"));
            var oldSpot = SeedData.Sighting("GJS001", ts: older);
            var newSpot = SeedData.Sighting("GJS001", ts: newer);
            db.Spotlogs.Add(oldSpot);
            db.Spotlogs.Add(newSpot);
            await db.SaveChangesAsync();
            spotIds[0] = oldSpot.SpotId;
            spotIds[1] = newSpot.SpotId;
            db.Photos.Add(new Photo { PhotoName = "one.jpg", MetalRing = "GJS001", SpotId = newSpot.SpotId });
            db.Photos.Add(new Photo { PhotoName = "two.jpg", MetalRing = "GJS001", SpotId = newSpot.SpotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var results = await client.GetFromJsonAsync<List<AdminSpotlogDto>>("/admin/birds/GJS001/spotlogs");

        results!.Count.ShouldBe(2);
        results[0].SpotId.ShouldBe(spotIds[1]);
        results[0].PhotoCount.ShouldBe(2);
        results[1].SpotId.ShouldBe(spotIds[0]);
        results[1].PhotoCount.ShouldBe(0);
    }

    [Fact]
    public async Task Listing_a_birds_spotlogs_includes_each_sightings_photos()
    {
        var spotIds = new int[2];
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS013"));
            var withPhotos = SeedData.Sighting("GJS013", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            var without = SeedData.Sighting("GJS013", ts: new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc));
            db.Spotlogs.Add(withPhotos);
            db.Spotlogs.Add(without);
            await db.SaveChangesAsync();
            spotIds[0] = withPhotos.SpotId;
            spotIds[1] = without.SpotId;
            db.Photos.Add(new Photo { PhotoName = "first one.jpg", MetalRing = "GJS013", SpotId = withPhotos.SpotId });
            await db.SaveChangesAsync();
            db.Photos.Add(new Photo { PhotoName = "second.jpg", MetalRing = "GJS013", SpotId = withPhotos.SpotId });
            // Tied to the bird only, not to either sighting.
            db.Photos.Add(new Photo { PhotoName = "loose.jpg", MetalRing = "GJS013" });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var results = await client.GetFromJsonAsync<List<AdminSpotlogDto>>("/admin/birds/GJS013/spotlogs");

        var photos = results![0].Photos;
        photos.Select(p => p.PhotoName).ShouldBe(["first one.jpg", "second.jpg"]);
        photos[0].Url.ShouldBe("/photos/first%20one.jpg");
        photos.ShouldAllBe(p => p.SpotId == spotIds[0]);
        results[1].SpotId.ShouldBe(spotIds[1]);
        results[1].Photos.ShouldBeEmpty();
    }

    [Fact]
    public async Task Updating_a_spotlog_changes_its_fields()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS002"));
            var spot = SeedData.Sighting("GJS002");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            Ts: new DateTime(2025, 3, 4, 0, 0, 0, DateTimeKind.Utc),
            SubmissionTs: new DateTime(2025, 3, 5, 0, 0, 0, DateTimeKind.Utc),
            Latitude: 51.4m,
            Longitude: -3.15m,
            Email: "changed@example.test",
            GridRef: "ST999999",
            PlaceName: "Elsewhere",
            Age: "Juvenile",
            Notes: "Updated notes",
            IsAlive: false);

        var response = await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminSpotlogDto>();
        updated!.PlaceName.ShouldBe("Elsewhere");
        updated.IsAlive.ShouldBeFalse();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var spotlog = await dbContext.Spotlogs.AsNoTracking().SingleAsync(s => s.SpotId == spotId);
        spotlog.Email.ShouldBe("changed@example.test");
        spotlog.Notes.ShouldBe("Updated notes");
        spotlog.IsAlive.ShouldBeFalse();
    }

    [Fact]
    public async Task Updating_a_spotlog_returns_its_photos()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS014"));
            var spot = SeedData.Sighting("GJS014");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
            db.Photos.Add(new Photo { PhotoName = "kept.jpg", MetalRing = "GJS014", SpotId = spotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, 51.4m, -3.15m, null, null, null, null, null, true);

        var response = await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request);

        var updated = await response.Content.ReadFromJsonAsync<AdminSpotlogDto>();
        updated!.PhotoCount.ShouldBe(1);
        updated.Photos.Select(p => p.Url).ShouldBe(["/photos/kept.jpg"]);
    }

    [Fact]
    public async Task Updating_a_spotlog_never_changes_its_spot_id_or_metal_ring()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS003"));
            var spot = SeedData.Sighting("GJS003");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, 51.4m, -3.15m, null, null, null, null, null, true);

        (await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var spotlog = await dbContext.Spotlogs.AsNoTracking().SingleAsync(s => s.SpotId == spotId);
        spotlog.MetalRing.ShouldBe("GJS003");
    }

    [Fact]
    public async Task Updating_an_unknown_spotlog_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, 51.4m, -3.15m, null, null, null, null, null, true);

        var response = await client.PutAsJsonAsync("/admin/spotlogs/999999", request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Updating_a_spotlog_with_an_out_of_range_latitude_is_rejected()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS004"));
            var spot = SeedData.Sighting("GJS004");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), null, 91m, -3.15m, null, null, null, null, null, true);

        var response = await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Updating_a_spotlog_with_a_sighting_date_in_the_future_is_rejected()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS005"));
            var spot = SeedData.Sighting("GJS005");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            this.Factory.Clock.UtcNow.AddDays(10), null, 51.4m, -3.15m, null, null, null, null, null, true);

        var response = await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Updating_a_spotlog_with_the_legacy_zero_date_sentinel_is_rejected()
    {
        // DateTime.MinValue is what ConvertZeroDateTime produces for a legacy MySQL
        // "0000-00-00" datetime — saving it here would corrupt the "most recent by Ts"
        // ordering the reconciler and SubmitSighting rely on for this ring going forward.
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS012"));
            var spot = SeedData.Sighting("GJS012");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(
            DateTime.MinValue, null, 51.4m, -3.15m, null, null, null, null, null, true);

        var response = await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Updating_a_spotlog_writes_an_audit_entry_with_the_before_and_after_values()
    {
        var spotId = 0;
        var originalTs = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS006"));
            var spot = SeedData.Sighting("GJS006", ts: originalTs, isAlive: true);
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateSpotlogRequest(originalTs, null, 51.38m, -3.13m, null, null, "Flat Holm", null, null, false);

        (await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var entry = await dbContext.AuditLogs.SingleAsync(a => a.Type == "DataChange");

        using var doc = JsonDocument.Parse(entry.Message!);
        var root = doc.RootElement;
        root.GetProperty("SpotId").GetInt32().ShouldBe(spotId);

        var changes = root.GetProperty("Changes");
        changes.GetProperty("IsAlive").GetProperty("Before").GetBoolean().ShouldBeTrue();
        changes.GetProperty("IsAlive").GetProperty("After").GetBoolean().ShouldBeFalse();

        // PlaceName didn't actually change ("Flat Holm" -> "Flat Holm") — must not appear.
        changes.TryGetProperty("PlaceName", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task Saving_a_spotlog_with_no_actual_changes_writes_no_audit_entry()
    {
        var spotId = 0;
        var ts = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS007"));
            var spot = SeedData.Sighting("GJS007", ts: ts, isAlive: true);
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Exactly the values SeedData.Sighting already sets.
        var request = new UpdateSpotlogRequest(ts, ts, 51.38m, -3.13m, null, null, "Flat Holm", null, null, true);

        (await client.PutAsJsonAsync($"/admin/spotlogs/{spotId}", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.AuditLogs.AnyAsync(a => a.Type == "DataChange")).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_a_spotlog_without_photos_removes_it()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS008"));
            var spot = SeedData.Sighting("GJS008");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/spotlogs/{spotId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_a_spotlog_whose_photo_file_cannot_be_removed_keeps_the_photo_hidden_and_not_served()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var spotId = await this.SeedSpotlogWithPhotoAsync("GJS010", name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await admin.DeleteAsync($"/admin/spotlogs/{spotId}");

        response.IsSuccessStatusCode.ShouldBeFalse();
        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
            (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeTrue();
            (await dbContext.Photos.SingleAsync(p => p.PhotoName == name)).IsHidden.ShouldBeTrue();
        }

        var anonymous = this.CreateClient();
        (await anonymous.GetAsync($"/photos/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/photos/thumb/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_a_spotlog_again_after_a_failed_file_removal_completes_the_deletion()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var spotId = await this.SeedSpotlogWithPhotoAsync("GJS011", name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;
        await admin.DeleteAsync($"/admin/spotlogs/{spotId}");
        this.Factory.PhotoStorage.FailOnDelete = false;

        var response = await admin.DeleteAsync($"/admin/spotlogs/{spotId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
        (await dbContext.Photos.AnyAsync(p => p.PhotoName == name)).ShouldBeFalse();
        (await this.Factory.PhotoStorage.OpenAsync(name, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_spotlog_whose_photo_file_cannot_be_removed_tells_the_admin_to_retry()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var spotId = await this.SeedSpotlogWithPhotoAsync("GJS012", name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await admin.DeleteAsync($"/admin/spotlogs/{spotId}");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("photo_file_not_deleted");
        problem["detail"].ToString().ShouldBe(
            "The sighting's photos are hidden but a photo file couldn't be removed. Please try again to finish deleting the sighting.");
    }

    [Fact]
    public async Task Deleting_a_spotlog_completes_even_if_the_request_is_cancelled_after_its_photo_files_are_removed()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var spotId = await this.SeedSpotlogWithPhotoAsync("GJS013", name);
        using var cts = new CancellationTokenSource();
        this.Factory.PhotoStorage.BeforeDelete = () =>
        {
            cts.Cancel();
            return Task.CompletedTask;
        };

        using (var scope = this.Factory.Services.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await Should.NotThrowAsync(() => sender.Send(new DeleteSpotlogCommand(spotId), cts.Token));
        }

        cts.IsCancellationRequested.ShouldBeTrue();
        using var checkScope = this.Factory.Services.CreateScope();
        var dbContext = checkScope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
        (await dbContext.Photos.AnyAsync(p => p.PhotoName == name)).ShouldBeFalse();
        (await this.Factory.PhotoStorage.OpenAsync(name, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_spotlog_with_photos_removes_the_photo_rows_too()
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS009"));
            var spot = SeedData.Sighting("GJS009");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
            db.Photos.Add(new Photo { PhotoName = "a.jpg", MetalRing = "GJS009", SpotId = spotId });
            db.Photos.Add(new Photo { PhotoName = "b.jpg", MetalRing = "GJS009", SpotId = spotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/spotlogs/{spotId}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
        (await dbContext.Photos.AnyAsync(p => p.SpotId == spotId)).ShouldBeFalse();
    }

    [Fact]
    public async Task Deleting_legacy_spotlogs_without_a_bird_row_or_ring_succeeds()
    {
        var spotIds = new int[2];
        await this.SeedAsync(async db =>
        {
            var withoutBird = SeedData.Sighting("GJNOBIRD");
            var withoutRing = SeedData.Sighting("GJNOBIRD");
            withoutRing.MetalRing = null;
            withoutRing.SubmissionId = Guid.NewGuid();
            db.Spotlogs.Add(withoutBird);
            db.Spotlogs.Add(withoutRing);
            await db.SaveChangesAsync();
            spotIds[0] = withoutBird.SpotId;
            spotIds[1] = withoutRing.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        foreach (var spotId in spotIds)
        {
            var response = await client.DeleteAsync($"/admin/spotlogs/{spotId}");

            response.StatusCode.ShouldBe(HttpStatusCode.NoContent, await response.Content.ReadAsStringAsync());
            using var scope = this.Factory.Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
            (await dbContext.Spotlogs.AnyAsync(s => s.SpotId == spotId)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Deleting_the_most_recent_dead_spotlog_revives_the_bird()
    {
        var spotIdToDelete = 0;
        await this.SeedAsync(async db =>
        {
            // The bird is currently Dead, derived from the newer (Feb) spotlog below.
            db.Birds.Add(SeedData.Bird(metalRing: "GJS010", alive: false));
            db.Spotlogs.Add(SeedData.Sighting("GJS010", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true));
            var deadSpot = SeedData.Sighting("GJS010", ts: new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: false);
            db.Spotlogs.Add(deadSpot);
            await db.SaveChangesAsync();
            spotIdToDelete = deadSpot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/spotlogs/{spotIdToDelete}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJS010");
        bird.Alive.ShouldBeTrue();
    }

    [Fact]
    public async Task Editing_a_spotlogs_date_to_no_longer_be_the_most_recent_re_derives_alive()
    {
        var spotIdToEdit = 0;
        await this.SeedAsync(async db =>
        {
            // The bird is currently Dead, derived from the Feb spotlog being the most recent.
            db.Birds.Add(SeedData.Bird(metalRing: "GJS011", alive: false));
            db.Spotlogs.Add(SeedData.Sighting("GJS011", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true));
            var deadSpot = SeedData.Sighting("GJS011", ts: new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: false);
            db.Spotlogs.Add(deadSpot);
            await db.SaveChangesAsync();
            spotIdToEdit = deadSpot.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Move the Feb (Dead) spotlog back to December — the January (Alive) one is now the
        // most recent, so the bird's Alive flag must flip back to true.
        var request = new UpdateSpotlogRequest(
            new DateTime(2024, 12, 1, 0, 0, 0, DateTimeKind.Utc), null, 51.4m, -3.15m, null, null, null, null, null, false);

        (await client.PutAsJsonAsync($"/admin/spotlogs/{spotIdToEdit}", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJS011");
        bird.Alive.ShouldBeTrue();
    }

    [Fact]
    public async Task Deleting_an_unknown_spotlog_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/admin/spotlogs/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Listing_and_deleting_spotlogs_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        (await client.GetAsync("/admin/birds/GJ0000/spotlogs")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.DeleteAsync("/admin/spotlogs/1")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    private async Task<int> SeedSpotlogWithPhotoAsync(string metalRing, string photoName)
    {
        var spotId = 0;
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: metalRing));
            var spot = SeedData.Sighting(metalRing);
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            spotId = spot.SpotId;
            db.Photos.Add(new Photo { PhotoName = photoName, MetalRing = metalRing, SpotId = spotId });
        });
        return spotId;
    }
}
