namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.News;
using Domain.Entities;
using Infrastructure.Html;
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
        created.Body.ShouldBe("<p>Ringing season has started.</p>");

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

    [Theory]
    [InlineData("<p>Hi<script>alert(1)</script></p>", "<p>Hi</p>")]
    [InlineData("<p onclick=\"alert(1)\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<img src=\"/photos/a.jpg\" onerror=\"alert(1)\">", "<img src=\"/photos/a.jpg\" loading=\"lazy\" decoding=\"async\">")]
    [InlineData("<a href=\"javascript:alert(1)\">Hi</a>", "<a rel=\"noopener noreferrer\" target=\"_blank\">Hi</a>")]
    [InlineData("<a href=\"jav&#x09;ascript:alert(1)\">Hi</a>", "<a rel=\"noopener noreferrer\" target=\"_blank\">Hi</a>")]
    [InlineData("<p style=\"background:url(javascript:alert(1))\">Hi</p>", "<p>Hi</p>")]
    [InlineData("<svg><p><style><img src=x onerror=alert(1)></style></p></svg>", "<p></p>")]
    public void Sanitizer_neutralises_script_injection(string input, string expected)
    {
        new GanssHtmlSanitizer().Sanitize(input).ShouldBe(expected);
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
        updated.Body.ShouldBe("<p>Updated body</p>");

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
    public async Task Deleting_a_news_item_succeeds_even_if_its_photo_file_cannot_be_removed()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var photoUpload = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();
        var created = await (await client.PostAsJsonAsync(
                "/admin/news",
                new CreateNewsRequest("With photo", $"<figure><img src=\"{photoUpload!.Url}\" alt=\"\"></figure>")))
            .Content.ReadFromJsonAsync<NewsItemDto>();
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await client.DeleteAsync($"/admin/news/{created!.Id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Deleting_a_news_item_deletes_its_referenced_photo_and_embed_files()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var photoUpload = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();
        var embedUpload = await (await client.PostAsync(
            "/admin/news/embeds", new MultipartFormDataContent { { HtmlContent(), "file", "map.html" } }))
            .Content.ReadFromJsonAsync<UploadNewsEmbedResult>();

        var created = await (await client.PostAsJsonAsync(
                "/admin/news",
                new CreateNewsRequest(
                    "With assets",
                    $"<figure><img src=\"{photoUpload!.Url}\" alt=\"\"></figure><iframe src=\"{embedUpload!.Url}\"></iframe>")))
            .Content.ReadFromJsonAsync<NewsItemDto>();

        var response = await client.DeleteAsync($"/admin/news/{created!.Id}");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var photoName = photoUpload.Url["/photos/".Length..];
        var embedName = embedUpload.Url["/embeds/".Length..];
        (await this.Factory.PhotoStorage.OpenAsync(photoName, CancellationToken.None)).ShouldBeNull();
        (await this.Factory.EmbedStorage.OpenAsync(embedName, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_news_item_never_deletes_a_photo_that_belongs_to_a_sighting()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var photoUpload = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "sighting-photo.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();
        var photoName = photoUpload!.Url["/photos/".Length..];

        await this.SeedAsync(db =>
        {
            db.Photos.Add(new Photo { PhotoName = photoName, MetalRing = null, SpotId = null });
            return Task.CompletedTask;
        });

        var created = await (await client.PostAsJsonAsync(
                "/admin/news",
                new CreateNewsRequest("Featuring a sighting", $"<img src=\"{photoUpload.Url}\" alt=\"\">")))
            .Content.ReadFromJsonAsync<NewsItemDto>();

        var response = await client.DeleteAsync($"/admin/news/{created!.Id}");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // The sighting-photo table still claims this name — the news feature must never delete a
        // file it doesn't own just because it also happened to embed it.
        (await this.Factory.PhotoStorage.OpenAsync(photoName, CancellationToken.None)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Deleting_a_news_item_keeps_a_photo_still_referenced_by_another_news_item()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var shared = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "shared.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();

        var firstPost = await (await client.PostAsJsonAsync(
                "/admin/news", new CreateNewsRequest("First post", $"<img src=\"{shared!.Url}\" alt=\"\">")))
            .Content.ReadFromJsonAsync<NewsItemDto>();
        await client.PostAsJsonAsync("/admin/news", new CreateNewsRequest("Second post", $"<img src=\"{shared.Url}\" alt=\"\">"));

        var response = await client.DeleteAsync($"/admin/news/{firstPost!.Id}");
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var photoName = shared.Url["/photos/".Length..];
        (await this.Factory.PhotoStorage.OpenAsync(photoName, CancellationToken.None)).ShouldNotBeNull();
    }

    [Fact]
    public async Task Updating_a_news_item_to_drop_a_photo_deletes_it_but_keeps_one_still_referenced()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var keptUpload = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "kept.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();
        var droppedUpload = await (await client.PostAsync(
            "/admin/news/photos", new MultipartFormDataContent { { JpegContent(), "file", "dropped.jpg" } }))
            .Content.ReadFromJsonAsync<UploadNewsPhotoResult>();

        var created = await (await client.PostAsJsonAsync(
                "/admin/news",
                new CreateNewsRequest(
                    "Two photos",
                    $"<img src=\"{keptUpload!.Url}\" alt=\"\"><img src=\"{droppedUpload!.Url}\" alt=\"\">")))
            .Content.ReadFromJsonAsync<NewsItemDto>();

        var response = await client.PutAsJsonAsync(
            $"/admin/news/{created!.Id}",
            new UpdateNewsRequest("Two photos", $"<img src=\"{keptUpload.Url}\" alt=\"\">"));
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        var keptName = keptUpload.Url["/photos/".Length..];
        var droppedName = droppedUpload.Url["/photos/".Length..];
        (await this.Factory.PhotoStorage.OpenAsync(keptName, CancellationToken.None)).ShouldNotBeNull();
        (await this.Factory.PhotoStorage.OpenAsync(droppedName, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_an_unknown_news_item_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/admin/news/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Uploading_a_photo_without_a_token_returns_401()
    {
        var client = this.CreateClient();
        var form = new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } };

        var response = await client.PostAsync("/admin/news/photos", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Uploading_a_photo_returns_a_url_under_photos()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } };

        var response = await client.PostAsync("/admin/news/photos", form);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<UploadNewsPhotoResult>();
        result!.Url.ShouldStartWith("/photos/");

        // The URL is immediately servable — proves the photo actually landed in storage, not
        // just that the endpoint returned a plausible-looking string.
        var photoResponse = await client.GetAsync(result.Url);
        photoResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Uploading_a_file_that_is_not_a_real_image_returns_400()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var notAnImage = new ByteArrayContent("this is not an image"u8.ToArray());
        notAnImage.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        var form = new MultipartFormDataContent { { notAnImage, "file", "fake.jpg" } };

        var response = await client.PostAsync("/admin/news/photos", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Creating_a_news_item_keeps_an_img_pointing_at_an_uploaded_photo()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var uploadForm = new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } };
        var uploadResponse = await client.PostAsync("/admin/news/photos", uploadForm);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadNewsPhotoResult>();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest("With photo", $"<p>Look</p><img src=\"{uploaded!.Url}\" alt=\"A gull\">"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldContain($"src=\"{uploaded.Url}\"");
    }

    [Fact]
    public async Task Creating_a_news_item_strips_an_img_pointing_outside_the_photos_route()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "Attempted hotlink",
                "<p>Before</p><img src=\"https://evil.example/tracker.png\" alt=\"x\"><p>After</p>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldNotContain("<img");
        created.Body.ShouldNotContain("evil.example");
        created.Body.ShouldContain("<p>Before</p>");
        created.Body.ShouldContain("<p>After</p>");
    }

    [Fact]
    public async Task Uploading_an_embed_without_a_token_returns_401()
    {
        var client = this.CreateClient();
        var form = new MultipartFormDataContent { { HtmlContent(), "file", "map.html" } };

        var response = await client.PostAsync("/admin/news/embeds", form);

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Uploading_an_embed_returns_a_url_under_embeds()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var form = new MultipartFormDataContent { { HtmlContent(), "file", "map.html" } };

        var response = await client.PostAsync("/admin/news/embeds", form);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var result = await response.Content.ReadFromJsonAsync<UploadNewsEmbedResult>();
        result!.Url.ShouldStartWith("/embeds/");

        // The URL is immediately servable — proves the embed actually landed in storage, not
        // just that the endpoint returned a plausible-looking string.
        var embedResponse = await client.GetAsync(result.Url);
        embedResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Uploading_a_file_that_is_not_html_returns_400()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var notHtml = new ByteArrayContent("this is not html"u8.ToArray());
        notHtml.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");
        var form = new MultipartFormDataContent { { notHtml, "file", "fake.html" } };

        var response = await client.PostAsync("/admin/news/embeds", form);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Creating_a_news_item_keeps_an_iframe_pointing_at_an_uploaded_embed_and_forces_a_sandbox()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var uploadForm = new MultipartFormDataContent { { HtmlContent(), "file", "map.html" } };
        var uploadResponse = await client.PostAsync("/admin/news/embeds", uploadForm);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadNewsEmbedResult>();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest("With map", $"<p>Look</p><iframe src=\"{uploaded!.Url}\"></iframe>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldContain($"src=\"{uploaded.Url}\"");
        created.Body.ShouldContain("sandbox=\"allow-scripts\"");
    }

    [Fact]
    public async Task Creating_a_news_item_strips_an_iframe_pointing_outside_the_embeds_route()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "Attempted embed",
                "<p>Before</p><iframe src=\"https://evil.example/steal.html\"></iframe><p>After</p>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldNotContain("<iframe");
        created.Body.ShouldNotContain("evil.example");
        created.Body.ShouldContain("<p>Before</p>");
        created.Body.ShouldContain("<p>After</p>");
    }

    [Fact]
    public async Task Creating_a_news_item_wraps_blank_line_separated_paragraphs_in_p_tags()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest("Plain text", "First paragraph.\n\nSecond paragraph."));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldBe("<p>First paragraph.</p>\n<p>Second paragraph.</p>");
    }

    [Fact]
    public async Task Updating_a_news_item_that_is_already_formatted_does_not_change_its_body()
    {
        var id = 0;
        await this.SeedAsync(async db =>
        {
            var item = new NewsItem
            {
                Title = "Original",
                Body = "<p>First paragraph.</p>\n<p>Second paragraph.</p>",
                CreatedTs = this.Factory.Clock.UtcNow,
            };
            db.News.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var response = await client.PutAsJsonAsync(
            $"/admin/news/{id}",
            new UpdateNewsRequest("Original", "<p>First paragraph.</p>\n<p>Second paragraph.</p>"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        updated!.Body.ShouldBe("<p>First paragraph.</p>\n<p>Second paragraph.</p>");
    }

    [Fact]
    public async Task Creating_a_news_item_keeps_a_figure_with_a_valid_photo_and_caption()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var uploadForm = new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } };
        var uploadResponse = await client.PostAsync("/admin/news/photos", uploadForm);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadNewsPhotoResult>();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "With caption",
                $"<figure><img src=\"{uploaded!.Url}\" alt=\"\"><figcaption>A gull at dawn</figcaption></figure>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldContain($"src=\"{uploaded.Url}\"");
        created.Body.ShouldContain("<figcaption>A gull at dawn</figcaption>");
    }

    [Fact]
    public async Task Creating_a_news_item_removes_an_empty_figcaption()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var uploadForm = new MultipartFormDataContent { { JpegContent(), "file", "photo.jpg" } };
        var uploadResponse = await client.PostAsync("/admin/news/photos", uploadForm);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadNewsPhotoResult>();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "No caption typed",
                $"<figure><img src=\"{uploaded!.Url}\" alt=\"\"><figcaption>   </figcaption></figure>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldNotContain("<figcaption");
        created.Body.ShouldContain("<figure");
        created.Body.ShouldContain($"src=\"{uploaded.Url}\"");
    }

    [Fact]
    public async Task Creating_a_news_item_removes_a_figure_whose_image_points_outside_the_photos_route()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "Attempted hotlink caption",
                "<p>Before</p><figure><img src=\"https://evil.example/tracker.png\" alt=\"\"><figcaption>Caption</figcaption></figure><p>After</p>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldNotContain("<figure");
        created.Body.ShouldNotContain("<figcaption");
        created.Body.ShouldNotContain("evil.example");
        created.Body.ShouldContain("<p>Before</p>");
        created.Body.ShouldContain("<p>After</p>");
    }

    [Fact]
    public async Task Creating_a_news_item_removes_a_figure_whose_only_image_is_nested_inside_an_empty_caption()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        // Malformed hand-written markup: the img sits inside the figcaption rather than beside
        // it. Since the figcaption is otherwise blank, it gets stripped — and with it, the only
        // img the figure had, so the figure itself must go too rather than survive empty.
        var response = await client.PostAsJsonAsync(
            "/admin/news",
            new CreateNewsRequest(
                "Malformed figure",
                "<p>Before</p><figure><figcaption><img src=\"/photos/20260101000000_abc123.jpg\" alt=\"\"></figcaption></figure><p>After</p>"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        created!.Body.ShouldNotContain("<figure");
        created.Body.ShouldNotContain("<figcaption");
        created.Body.ShouldNotContain("<img");
        created.Body.ShouldContain("<p>Before</p>");
        created.Body.ShouldContain("<p>After</p>");
    }

    [Fact]
    public async Task Updating_a_news_item_with_a_figure_body_does_not_change_it()
    {
        // The sanitizer forces loading="lazy" decoding="async" onto every <img> on every pass
        // (see GanssHtmlSanitizer.PostProcessNode), so the fixed point already carries them —
        // a body without those attributes is not idempotent under sanitization.
        const string body = "<figure><img src=\"/photos/20260101000000_abc123.jpg\" alt=\"\" loading=\"lazy\" decoding=\"async\"><figcaption>Caption</figcaption></figure>";
        var id = 0;
        await this.SeedAsync(async db =>
        {
            var item = new NewsItem { Title = "Original", Body = body, CreatedTs = this.Factory.Clock.UtcNow };
            db.News.Add(item);
            await db.SaveChangesAsync();
            id = item.Id;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var response = await client.PutAsJsonAsync($"/admin/news/{id}", new UpdateNewsRequest("Original", body));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<NewsItemDto>();
        updated!.Body.ShouldBe(body);
    }

    [Fact]
    public async Task Creating_a_news_item_whose_body_exceeds_the_maximum_length_returns_400()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var tooLong = new string('a', NewsBodyLimits.MaxBodyLength + 1);

        var response = await client.PostAsJsonAsync("/admin/news", new CreateNewsRequest("Title", tooLong));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Requesting_an_embed_with_a_name_that_was_never_uploaded_returns_404_not_500()
    {
        var client = this.CreateClient();

        // Both shapes a client-controlled name could take: one that merely doesn't exist, and one
        // this storage could never have generated (arbitrarily long/malformed) — neither should
        // reach the filesystem call that could otherwise throw PathTooLongException/IOException.
        var missing = await client.GetAsync("/embeds/20260101000000_deadbeefdeadbeefdeadbeefdeadbeef.html");
        var malformed = await client.GetAsync($"/embeds/{new string('a', 300)}.html");

        missing.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        malformed.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Requesting_an_embed_directly_carries_the_sandboxing_headers()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var uploadForm = new MultipartFormDataContent { { HtmlContent(), "file", "map.html" } };
        var uploadResponse = await client.PostAsync("/admin/news/embeds", uploadForm);
        var uploaded = await uploadResponse.Content.ReadFromJsonAsync<UploadNewsEmbedResult>();

        var response = await this.CreateClient().GetAsync(uploaded!.Url);

        // These are what keep the embed safely isolated for a visitor who navigates to it
        // directly, outside the sandboxed <iframe> the frontend normally renders it in — a
        // future change to this endpoint that dropped them would otherwise still pass every
        // other embed test.
        response.Headers.GetValues("Content-Security-Policy").ShouldContain("sandbox allow-scripts");
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
    }

    private static readonly byte[] ValidJpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private static ByteArrayContent JpegContent()
    {
        var content = new ByteArrayContent(ValidJpegBytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        return content;
    }

    private static ByteArrayContent HtmlContent()
    {
        var bytes = "<!doctype html><html><head></head><body><p>Map</p></body></html>"u8.ToArray();
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("text/html");
        return content;
    }
}
