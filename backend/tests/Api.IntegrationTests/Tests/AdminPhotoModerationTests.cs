namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Application.Abstractions;
using Application.Features.Admin.Photos;
using Domain.Entities;
using Infrastructure.Persistence;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>An administrator can review, hide, restore and delete one photo at a time.</summary>
public sealed class AdminPhotoModerationTests : IntegrationTestBase
{
    public AdminPhotoModerationTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Theory]
    [InlineData("PUT", "review")]
    [InlineData("PUT", "hide")]
    [InlineData("PUT", "show")]
    [InlineData("DELETE", "")]
    public async Task Moderating_a_photo_without_a_token_returns_401(string method, string action)
    {
        var url = action.Length == 0 ? "/admin/photos/1" : $"/admin/photos/1/{action}";

        var response = await this.CreateClient().SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Approving_a_photo_stamps_the_review_time_and_leaves_it_visible()
    {
        var id = await this.SeedPhotoAsync();
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PutAsync($"/admin/photos/{id}/review", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var photo = await this.LoadAsync(id);
        photo!.ReviewedAt.ShouldBe(this.Factory.Clock.UtcNow);
        photo.IsHidden.ShouldBeFalse();
    }

    [Fact]
    public async Task Hiding_a_photo_hides_it_and_marks_it_reviewed_then_showing_it_restores_it()
    {
        var id = await this.SeedPhotoAsync();
        var client = await this.CreateAuthenticatedClientAsync();

        (await client.PutAsync($"/admin/photos/{id}/hide", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var hidden = await this.LoadAsync(id);
        hidden!.IsHidden.ShouldBeTrue();
        hidden.ReviewedAt.ShouldNotBeNull();

        (await client.PutAsync($"/admin/photos/{id}/show", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.LoadAsync(id))!.IsHidden.ShouldBeFalse();
    }

    [Fact]
    public async Task Reviewing_a_reported_photo_takes_it_out_of_the_reported_filter()
    {
        var photo = new Photo
        {
            PhotoName = "reported.jpg",
            ReviewedAt = this.Factory.Clock.UtcNow.AddDays(-2),
            ReportCount = 1,
            LastReportedAt = this.Factory.Clock.UtcNow.AddDays(-1),
        };
        await this.SeedAsync(db =>
        {
            db.Photos.Add(photo);
            return Task.CompletedTask;
        });
        var client = await this.CreateAuthenticatedClientAsync();

        var before = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos?filter=reported");
        before!.TotalCount.ShouldBe(1);

        (await client.PutAsync($"/admin/photos/{photo.Id}/review", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var after = await client.GetFromJsonAsync<GalleryPhotosResponse>("/admin/photos?filter=reported");
        after!.TotalCount.ShouldBe(0);
        (await this.LoadAsync(photo.Id))!.ReportCount.ShouldBe(1);
    }

    [Fact]
    public async Task Deleting_a_photo_removes_its_row_and_its_file_but_not_the_sighting()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var id = await this.SeedPhotoAsync(name);
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync($"/admin/photos/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.LoadAsync(id)).ShouldBeNull();
        (await this.Factory.PhotoStorage.OpenAsync(name, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_photo_whose_file_cannot_be_removed_keeps_it_hidden_and_not_served()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var id = await this.SeedPhotoAsync(name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await admin.DeleteAsync($"/admin/photos/{id}");

        response.IsSuccessStatusCode.ShouldBeFalse();
        (await this.LoadAsync(id))!.IsHidden.ShouldBeTrue();
        var anonymous = this.CreateClient();
        (await anonymous.GetAsync($"/photos/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await anonymous.GetAsync($"/photos/thumb/{name}")).StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Deleting_a_photo_whose_file_cannot_be_removed_tells_the_admin_to_retry()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var id = await this.SeedPhotoAsync(name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;

        var response = await admin.DeleteAsync($"/admin/photos/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("photo_file_not_deleted");
        problem["detail"].ToString().ShouldBe(
            "The photo is hidden but its file couldn't be removed. Please try again to finish deleting it.");
    }

    [Fact]
    public async Task Deleting_a_photo_completes_even_if_the_request_is_cancelled_after_the_file_is_removed()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var id = await this.SeedPhotoAsync(name);
        using var cts = new CancellationTokenSource();
        this.Factory.PhotoStorage.BeforeDelete = () =>
        {
            cts.Cancel();
            return Task.CompletedTask;
        };

        using (var scope = this.Factory.Services.CreateScope())
        {
            var sender = scope.ServiceProvider.GetRequiredService<ISender>();
            await Should.NotThrowAsync(() => sender.Send(new DeletePhotoCommand(id), cts.Token));
        }

        cts.IsCancellationRequested.ShouldBeTrue();
        (await this.LoadAsync(id)).ShouldBeNull();
        (await this.Factory.PhotoStorage.OpenAsync(name, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_again_after_a_failed_file_removal_completes_the_deletion()
    {
        var name = await this.Factory.PhotoStorage.SaveAsync(new PhotoContent("p.jpg", "image/jpeg", [1]), CancellationToken.None);
        var id = await this.SeedPhotoAsync(name);
        var admin = await this.CreateAuthenticatedClientAsync();
        this.Factory.PhotoStorage.FailOnDelete = true;
        await admin.DeleteAsync($"/admin/photos/{id}");
        this.Factory.PhotoStorage.FailOnDelete = false;

        var response = await admin.DeleteAsync($"/admin/photos/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        (await this.LoadAsync(id)).ShouldBeNull();
        (await this.Factory.PhotoStorage.OpenAsync(name, CancellationToken.None)).ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_a_photo_is_recorded_in_the_audit_log()
    {
        var id = await this.SeedPhotoAsync();
        var client = await this.CreateAuthenticatedClientAsync();

        await client.DeleteAsync($"/admin/photos/{id}");

        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await db.AuditLogs.AnyAsync(a => a.Class == typeof(DeletePhotoCommand).FullName)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("PUT", "review")]
    [InlineData("PUT", "hide")]
    [InlineData("PUT", "show")]
    [InlineData("DELETE", "")]
    public async Task Moderating_a_photo_that_does_not_exist_returns_404(string method, string action)
    {
        var url = action.Length == 0 ? "/admin/photos/999999" : $"/admin/photos/999999/{action}";
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.SendAsync(new HttpRequestMessage(new HttpMethod(method), url));

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<int> SeedPhotoAsync(string name = "seeded.jpg")
    {
        var photo = new Photo { PhotoName = name };
        await this.SeedAsync(db =>
        {
            db.Photos.Add(photo);
            return Task.CompletedTask;
        });
        return photo.Id;
    }

    private async Task<Photo?> LoadAsync(int id)
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Photos.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
    }
}
