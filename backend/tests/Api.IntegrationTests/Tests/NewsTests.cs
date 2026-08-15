namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.News;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class NewsTests : IntegrationTestBase
{
    public NewsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Listing_news_is_public()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/news");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Listing_news_returns_seeded_items_newest_first()
    {
        await this.SeedAsync(db =>
        {
            db.News.Add(new NewsItem { Title = "Older", Body = "First", CreatedTs = this.Factory.Clock.UtcNow.AddDays(-1) });
            db.News.Add(new NewsItem { Title = "Newer", Body = "Second", CreatedTs = this.Factory.Clock.UtcNow });
            return Task.CompletedTask;
        });

        var client = this.CreateClient();

        var items = await client.GetFromJsonAsync<List<NewsItemDto>>("/news");

        items!.Count.ShouldBe(2);
        items[0].Title.ShouldBe("Newer");
        items[1].Title.ShouldBe("Older");
    }

    [Fact]
    public async Task Creating_news_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.PostAsJsonAsync("/admin/news", new CreateNewsRequest("Title", "Body"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Updating_news_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.PutAsJsonAsync("/admin/news/1", new UpdateNewsRequest("Title", "Body"));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Deleting_news_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.DeleteAsync("/admin/news/1");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Creating_a_news_item_returns_201_and_it_appears_in_the_public_list()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news", new CreateNewsRequest("Season opens", "Ringing season has started."));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Title.ShouldBe("Season opens");
        created.Body.ShouldBe("Ringing season has started.");

        var publicClient = this.CreateClient();
        var items = await publicClient.GetFromJsonAsync<List<NewsItemDto>>("/news");
        items!.ShouldContain(n => n.Title == "Season opens");
    }

    [Fact]
    public async Task Creating_a_news_item_with_a_blank_title_returns_400()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync("/admin/news", new CreateNewsRequest("", "Body"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Creating_a_news_item_sanitizes_the_body_but_keeps_safe_formatting()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest("Alert", "<p>Hello <strong>world</strong></p><script>alert('xss')</script>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldContain("<strong>world</strong>");
        created.Body.ShouldNotContain("<script>");
        created.Body.ShouldNotContain("alert(");
    }

    [Fact]
    public async Task Updating_a_news_item_changes_title_and_body_but_not_its_created_date()
    {
        var createdTs = this.Factory.Clock.UtcNow.AddDays(-3);
        var id = 0;
        await this.SeedAsync(async db =>
        {
            var item = new NewsItem { Title = "Original", Body = "Original body", CreatedTs = createdTs };
            db.News.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var response = await client.PutAsJsonAsync($"/admin/news/{id}", new UpdateNewsRequest("Updated", "Updated body"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        updated!.Title.ShouldBe("Updated");
        updated.Body.ShouldBe("Updated body");

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var stored = await dbContext.News.SingleAsync(n => n.Id == id);
        stored.CreatedTs.ShouldBe(createdTs);
    }

    [Fact]
    public async Task Updating_an_unknown_news_item_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync("/admin/news/999999", new UpdateNewsRequest("Title", "Body"));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_a_news_item_removes_it_from_the_public_list()
    {
        var id = 0;
        await this.SeedAsync(async db =>
        {
            var item = new NewsItem { Title = "To delete", Body = "Body", CreatedTs = this.Factory.Clock.UtcNow };
            db.News.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var response = await client.DeleteAsync($"/admin/news/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var publicClient = this.CreateClient();
        var items = await publicClient.GetFromJsonAsync<List<NewsItemDto>>("/news");
        items!.ShouldNotContain(n => n.Id == id);
    }

    [Fact]
    public async Task Deleting_an_unknown_news_item_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/admin/news/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
