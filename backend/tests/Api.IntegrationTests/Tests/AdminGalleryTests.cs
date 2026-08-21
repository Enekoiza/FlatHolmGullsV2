namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin.Photos;
using Domain.Entities;
using Shouldly;
using Xunit;

/// <summary>
/// The admin Gallery tab lists every sighting photo alongside the gull and dates it belongs to
/// — see AdminSpotlogEditTests for the (count-only) photo view used elsewhere in admin.
/// </summary>
public sealed class AdminGalleryTests : IntegrationTestBase
{
    public AdminGalleryTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Listing_photos_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/admin/photos");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task A_photo_linked_to_a_sighting_includes_the_gulls_display_ring_and_both_dates()
    {
        var sightedAt = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var registeredAt = new DateTime(2026, 6, 2, 9, 30, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS001", colourRingCode: "J64", colourRingColour: "Blue"));
            var spot = SeedData.Sighting("GJS001", ts: sightedAt, submissionTs: registeredAt);
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            db.Photos.Add(new Photo { PhotoName = "one.jpg", MetalRing = "GJS001", SpotId = spot.SpotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        result!.TotalCount.ShouldBe(1);
        var photo = result.Photos.ShouldHaveSingleItem();
        photo.PhotoName.ShouldBe("one.jpg");
        photo.Url.ShouldBe("/photos/one.jpg");
        photo.MetalRing.ShouldBe("GJS001");
        photo.DisplayRing.ShouldBe("Blue J64");
        photo.SightedDate.ShouldBe(sightedAt);
        photo.SightedDateDisplay.ShouldNotBeNullOrWhiteSpace();
        photo.SubmissionDate.ShouldBe(registeredAt);
        photo.SubmissionDateDisplay.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task A_photo_with_no_spotlog_link_has_no_dates_but_still_appears()
    {
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "orphan.jpg", MetalRing = null, SpotId = null });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        var photo = result!.Photos.ShouldHaveSingleItem();
        photo.DisplayRing.ShouldBeNull();
        photo.SightedDate.ShouldBeNull();
        photo.SightedDateDisplay.ShouldBeNull();
        photo.SubmissionDate.ShouldBeNull();
        photo.SubmissionDateDisplay.ShouldBeNull();
    }

    [Fact]
    public async Task A_legacy_sighting_with_no_submission_date_still_shows_the_sighted_date()
    {
        var sightedAt = new DateTime(2020, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            var spot = SeedData.Sighting("GJS002", ts: sightedAt);
            spot.SubmissionTs = null;
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            db.Photos.Add(new Photo { PhotoName = "legacy.jpg", MetalRing = "GJS002", SpotId = spot.SpotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        var photo = result!.Photos.ShouldHaveSingleItem();
        photo.SightedDate.ShouldBe(sightedAt);
        photo.SubmissionDate.ShouldBeNull();
        photo.SubmissionDateDisplay.ShouldBeNull();
    }

    [Fact]
    public async Task Photos_are_ordered_most_recently_registered_first_with_unlinked_photos_last()
    {
        var older = new DateTime(2024, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            var oldSpot = SeedData.Sighting("GJS003", ts: older, submissionTs: older);
            var newSpot = SeedData.Sighting("GJS003", ts: newer, submissionTs: newer);
            db.Spotlogs.Add(oldSpot);
            db.Spotlogs.Add(newSpot);
            await db.SaveChangesAsync();
            db.Photos.Add(new Photo { PhotoName = "older.jpg", MetalRing = "GJS003", SpotId = oldSpot.SpotId });
            db.Photos.Add(new Photo { PhotoName = "newer.jpg", MetalRing = "GJS003", SpotId = newSpot.SpotId });
            db.Photos.Add(new Photo { PhotoName = "unlinked.jpg", MetalRing = null, SpotId = null });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        result!.Photos.Select(p => p.PhotoName).ShouldBe(["newer.jpg", "older.jpg", "unlinked.jpg"]);
    }

    [Fact]
    public async Task Photos_are_paged_instead_of_all_returned_at_once()
    {
        await this.SeedAsync(db =>
        {
            for (var i = 0; i < 3; i++)
            {
                db.Photos.Add(new Photo { PhotoName = $"photo{i}.jpg", MetalRing = null, SpotId = null });
            }

            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var firstPage = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos?page=1&pageSize=2");
        var secondPage = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos?page=2&pageSize=2");

        firstPage!.TotalCount.ShouldBe(3);
        firstPage.Page.ShouldBe(1);
        firstPage.PageSize.ShouldBe(2);
        firstPage.Photos.Count.ShouldBe(2);

        secondPage!.TotalCount.ShouldBe(3);
        secondPage.Page.ShouldBe(2);
        secondPage.Photos.Count.ShouldBe(1);

        firstPage.Photos.Select(p => p.Id).Intersect(secondPage.Photos.Select(p => p.Id)).ShouldBeEmpty();
    }
}
