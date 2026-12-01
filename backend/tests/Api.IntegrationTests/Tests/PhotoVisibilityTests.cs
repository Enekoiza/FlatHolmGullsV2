namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Abstractions;
using Application.Features.Birds.Lookup;
using Domain.Entities;
using Shouldly;
using Xunit;

/// <summary>
/// Photos are published straight away; an administrator can hide one afterwards, and a hidden
/// photo must disappear from every public route.
/// </summary>
public sealed class PhotoVisibilityTests : IntegrationTestBase
{
    public PhotoVisibilityTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task A_hidden_photo_is_left_out_of_the_bird_lookup_while_a_visible_one_stays()
    {
        await this.SeedBirdWithPhotosAsync("GJ2001", ("shown.jpg", false), ("hidden.jpg", true));

        var response = await this.CreateClient().GetFromJsonAsync<BirdLookupResponse>("/birds/lookup?metalRing=GJ2001");

        var photo = response!.Birds.ShouldHaveSingleItem().Photos.ShouldHaveSingleItem();
        photo.PhotoName.ShouldBe("shown.jpg");
    }

    [Fact]
    public async Task A_hidden_photo_returns_404_from_both_the_download_and_thumbnail_routes()
    {
        var name = await this.StoreAsync();
        await this.SeedPhotoAsync(name, isHidden: true);
        var client = this.CreateClient();

        (await client.GetAsync($"/photos/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await client.GetAsync($"/photos/thumb/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_visible_photo_is_still_served_with_its_long_lived_cache_header()
    {
        var name = await this.StoreAsync();
        await this.SeedPhotoAsync(name, isHidden: false);

        var response = await this.CreateClient().GetAsync($"/photos/{name}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl!.MaxAge.ShouldBe(TimeSpan.FromDays(365));
    }

    [Fact]
    public async Task A_stored_file_with_no_database_row_is_still_served()
    {
        var name = await this.StoreAsync();

        var response = await this.CreateClient().GetAsync($"/photos/{name}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private Task<string> StoreAsync() =>
        this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1, 2, 3]), CancellationToken.None);

    private Task SeedPhotoAsync(string name, bool isHidden) => this.SeedAsync(db =>
    {
        db.Photos.Add(new Photo { PhotoName = name, IsHidden = isHidden });
        return Task.CompletedTask;
    });

    private async Task SeedBirdWithPhotosAsync(string ring, params (string Name, bool Hidden)[] photos)
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: ring));
            foreach (var (name, hidden) in photos)
            {
                db.Photos.Add(new Photo { PhotoName = name, MetalRing = ring, IsHidden = hidden });
            }

            return Task.CompletedTask;
        });
    }
}
