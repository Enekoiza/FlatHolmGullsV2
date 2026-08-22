namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Application.Features.Admin.Photos;
using Shouldly;
using Xunit;

/// <summary>
/// Every sighting submitted for the same calendar date shares an identical Ts (midnight), so
/// ties are the norm rather than the exception. Without a unique tiebreaker on the ORDER BY,
/// paging through tied rows with Skip/Take is not guaranteed stable across queries — a row can
/// repeat on a later page or be skipped entirely.
/// </summary>
public sealed class AdminSightingsPaginationTests : IntegrationTestBase
{
    public AdminSightingsPaginationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Paging_through_sightings_with_identical_timestamps_returns_every_row_exactly_once()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var sameDay = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);

        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird());
            await db.SaveChangesAsync();

            for (var i = 0; i < 10; i++)
            {
                db.Spotlogs.Add(SeedData.Sighting("GJ1234", ts: sameDay, submissionTs: sameDay));
            }
        });

        var seenSpotIds = new HashSet<int>();
        for (var page = 1; page <= 5; page++)
        {
            var result = await client.GetFromJsonAsync<SightingsPageDto>($"/admin/sightings?page={page}&pageSize=2");
            result!.Items.Count.ShouldBe(2);
            foreach (var item in result.Items)
            {
                seenSpotIds.Add(item.SpotId).ShouldBeTrue($"SpotId {item.SpotId} was returned on more than one page.");
            }
        }

        seenSpotIds.Count.ShouldBe(10);
    }

    /// <summary>
    /// (page - 1) * pageSize computed in int overflows for a large enough page — e.g.
    /// page=5,000,000 * pageSize=500 wraps to a negative number, which Skip() rejects with an
    /// ArgumentException (an unhandled 500) instead of the empty page a merely out-of-range page
    /// should return.
    /// </summary>
    [Fact]
    public async Task A_page_number_large_enough_to_overflow_int_arithmetic_returns_an_empty_page_not_a_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird()); return Task.CompletedTask; });

        var response = await client.GetAsync("/admin/sightings?page=5000000&pageSize=500");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<SightingsPageDto>();
        result!.Items.ShouldBeEmpty();
    }

    [Fact]
    public async Task Gallery_photos_page_number_large_enough_to_overflow_int_arithmetic_returns_an_empty_page_not_a_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/photos?page=5000000&pageSize=500");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<GalleryPhotosResponse>();
        result!.Photos.ShouldBeEmpty();
    }
}
