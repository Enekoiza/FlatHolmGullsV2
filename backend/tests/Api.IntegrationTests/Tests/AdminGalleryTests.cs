namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Abstractions;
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

    [Theory]
    [InlineData("7")]
    [InlineData("1")]
    [InlineData("pending,hidden")]
    [InlineData("bogus")]
    public async Task An_unrecognised_filter_returns_400(string filter)
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/admin/photos?filter={Uri.EscapeDataString(filter)}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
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
        photo.Url.ShouldBe($"/admin/photos/{photo.Id}/file");
        photo.ThumbnailUrl.ShouldBe($"/admin/photos/{photo.Id}/thumb");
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
    public async Task A_photos_own_metal_ring_takes_precedence_over_its_linked_sightings_ring()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJS004", colourRingCode: "OWN", colourRingColour: "Red"));
            db.Birds.Add(SeedData.Bird(metalRing: "GJS005", colourRingCode: "SPOT", colourRingColour: "Green"));
            var spot = SeedData.Sighting("GJS005");
            db.Spotlogs.Add(spot);
            await db.SaveChangesAsync();
            // A denormalised photo.MetalRing that disagrees with the spotlog it's linked to
            // (legacy/imported data) — the photo's own ring wins, pinning the precedence
            // GalleryPhotosQueryHandler documents.
            db.Photos.Add(new Photo { PhotoName = "disagreement.jpg", MetalRing = "GJS004", SpotId = spot.SpotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        var photo = result!.Photos.ShouldHaveSingleItem();
        photo.MetalRing.ShouldBe("GJS004");
        photo.DisplayRing.ShouldBe("Red OWN");
    }

    [Fact]
    public async Task A_whitespace_only_metal_ring_is_treated_as_unattributed()
    {
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "blank-ring.jpg", MetalRing = "   ", SpotId = null });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        var photo = result!.Photos.ShouldHaveSingleItem();
        photo.MetalRing.ShouldBeNull();
        photo.DisplayRing.ShouldBeNull();
    }

    [Fact]
    public async Task A_legacy_photo_with_no_submission_date_sorts_by_its_sighted_date_among_the_rest()
    {
        var registeredRecently = new DateTime(2025, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        var legacySightedInBetween = new DateTime(2023, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var registeredLongAgo = new DateTime(2021, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(async db =>
        {
            var recentSpot = SeedData.Sighting("GJS006", ts: registeredRecently, submissionTs: registeredRecently);
            var legacySpot = SeedData.Sighting("GJS006", ts: legacySightedInBetween);
            legacySpot.SubmissionTs = null;
            var oldSpot = SeedData.Sighting("GJS006", ts: registeredLongAgo, submissionTs: registeredLongAgo);
            db.Spotlogs.Add(recentSpot);
            db.Spotlogs.Add(legacySpot);
            db.Spotlogs.Add(oldSpot);
            await db.SaveChangesAsync();
            db.Photos.Add(new Photo { PhotoName = "recent.jpg", MetalRing = "GJS006", SpotId = recentSpot.SpotId });
            db.Photos.Add(new Photo { PhotoName = "legacy.jpg", MetalRing = "GJS006", SpotId = legacySpot.SpotId });
            db.Photos.Add(new Photo { PhotoName = "old.jpg", MetalRing = "GJS006", SpotId = oldSpot.SpotId });
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        // Falls back to Ts (2023) only for the null-SubmissionTs row, which sorts it between the
        // two SubmissionTs-driven rows rather than always last — proving the fallback is per-row,
        // not "unlinked/legacy always sinks to the bottom".
        result!.Photos.Select(p => p.PhotoName).ShouldBe(["recent.jpg", "legacy.jpg", "old.jpg"]);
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

    [Fact]
    public async Task Each_photo_reports_its_moderation_state()
    {
        var reviewedAt = new DateTime(2026, 6, 3, 8, 0, 0, DateTimeKind.Utc);
        var reportedAt = new DateTime(2026, 6, 4, 8, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo
            {
                PhotoName = "state.jpg",
                IsHidden = true,
                ReviewedAt = reviewedAt,
                ReportCount = 2,
                LastReportedAt = reportedAt,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        var photo = result!.Photos.ShouldHaveSingleItem();
        photo.IsHidden.ShouldBeTrue();
        photo.ReviewedAt.ShouldBe(reviewedAt);
        photo.ReportCount.ShouldBe(2);
        photo.LastReportedAt.ShouldBe(reportedAt);
    }

    [Theory]
    [InlineData("pending", "pending.jpg")]
    [InlineData("hidden", "hidden.jpg")]
    [InlineData("reported", "reported.jpg")]
    public async Task The_filter_narrows_the_list_and_the_total_to_the_matching_photos(string filter, string expected)
    {
        var reviewed = new DateTime(2026, 6, 3, 8, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "pending.jpg" });
            db.Photos.Add(new Photo { PhotoName = "hidden.jpg", IsHidden = true, ReviewedAt = reviewed });
            db.Photos.Add(new Photo { PhotoName = "reported.jpg", ReviewedAt = reviewed, ReportCount = 1, LastReportedAt = reviewed.AddDays(1) });
            db.Photos.Add(new Photo { PhotoName = "clean.jpg", ReviewedAt = reviewed });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>($"/admin/photos?filter={filter}");

        result!.TotalCount.ShouldBe(1);
        result.Photos.ShouldHaveSingleItem().PhotoName.ShouldBe(expected);
    }

    [Fact]
    public async Task The_reported_filter_lists_only_photos_reported_since_their_last_review()
    {
        var t0 = new DateTime(2026, 6, 3, 8, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "never-reviewed.jpg", ReportCount = 1, LastReportedAt = t0 });
            db.Photos.Add(new Photo { PhotoName = "reported-after-review.jpg", ReviewedAt = t0, ReportCount = 2, LastReportedAt = t0.AddHours(1) });
            db.Photos.Add(new Photo { PhotoName = "reviewed-after-report.jpg", ReviewedAt = t0.AddHours(1), ReportCount = 3, LastReportedAt = t0 });
            db.Photos.Add(new Photo { PhotoName = "reviewed-same-instant.jpg", ReviewedAt = t0, ReportCount = 1, LastReportedAt = t0 });
            db.Photos.Add(new Photo { PhotoName = "clean.jpg", ReviewedAt = t0 });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos?filter=reported");

        result!.TotalCount.ShouldBe(2);
        result.Photos.Select(p => p.PhotoName).ShouldBe(["never-reviewed.jpg", "reported-after-review.jpg"], ignoreOrder: true);
    }

    [Fact]
    public async Task Without_a_filter_every_photo_is_listed()
    {
        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = "a.jpg" });
            db.Photos.Add(new Photo { PhotoName = "b.jpg", IsHidden = true });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos");

        result!.TotalCount.ShouldBe(2);
    }

    [Fact]
    public async Task A_hidden_photo_is_served_to_an_admin_from_the_file_and_thumb_routes()
    {
        var name = await this.StoreAsync();
        var id = await this.SeedPhotoAsync(name, isHidden: true);
        var client = await this.CreateAuthenticatedClientAsync();

        foreach (var route in new[] { "file", "thumb" })
        {
            var response = await client.GetAsync($"/admin/photos/{id}/{route}");

            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            response.Headers.CacheControl!.Private.ShouldBeTrue();
            response.Headers.CacheControl.Public.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task The_admin_photo_file_routes_require_a_token()
    {
        var name = await this.StoreAsync();
        var id = await this.SeedPhotoAsync(name, isHidden: true);
        var client = this.CreateClient();

        (await client.GetAsync($"/admin/photos/{id}/file")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await client.GetAsync($"/admin/photos/{id}/thumb")).StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task An_unknown_photo_id_returns_404_from_the_admin_file_routes()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        (await client.GetAsync("/admin/photos/999999/file")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync("/admin/photos/999999/thumb")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_photo_whose_file_is_missing_returns_404_from_the_admin_file_route()
    {
        var id = await this.SeedPhotoAsync("missing.jpg", isHidden: false);
        var client = await this.CreateAuthenticatedClientAsync();

        (await client.GetAsync($"/admin/photos/{id}/file")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private Task<string> StoreAsync() =>
        this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1, 2, 3]), CancellationToken.None);

    private async Task<int> SeedPhotoAsync(string name, bool isHidden)
    {
        var photo = new Photo { PhotoName = name, IsHidden = isHidden };
        await this.SeedAsync(db =>
        {
            db.Photos.Add(photo);
            return Task.CompletedTask;
        });
        return photo.Id;
    }
}
