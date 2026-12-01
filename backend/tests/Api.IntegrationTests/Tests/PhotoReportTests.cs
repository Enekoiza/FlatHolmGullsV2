namespace Api.IntegrationTests.Tests;

using System.Net;
using Api.IntegrationTests.Harness;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>Anyone can report a photo; the report is counted and the administrators are emailed.</summary>
public sealed class PhotoReportTests : IntegrationTestBase
{
    private static int nextClientOctet = 10;

    public PhotoReportTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Reporting_a_photo_returns_204_counts_the_report_and_keeps_the_photo_visible()
    {
        var id = await this.SeedPhotoAsync();

        var response = await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var photo = await this.LoadAsync(id);
        photo.ReportCount.ShouldBe(1);
        photo.LastReportedAt.ShouldBe(this.Factory.Clock.UtcNow);
        photo.IsHidden.ShouldBeFalse();
    }

    [Fact]
    public async Task Reporting_the_same_photo_again_increments_the_count()
    {
        var id = await this.SeedPhotoAsync();
        var client = this.CreateReporterClient();

        await client.PostAsync($"/photos/{id}/report", null);
        await client.PostAsync($"/photos/{id}/report", null);

        (await this.LoadAsync(id)).ReportCount.ShouldBe(2);
    }

    [Fact]
    public async Task Reporting_a_photo_that_does_not_exist_returns_404()
    {
        var response = await this.CreateReporterClient().PostAsync("/photos/999999/report", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task A_report_emails_each_active_admin_recipient_and_nobody_else()
    {
        var id = await this.SeedPhotoAsync(ring: "GJ3001");
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient { Email = "on@example.test", IsActive = true });
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient { Email = "off@example.test", IsActive = false });
            return Task.CompletedTask;
        });

        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        var email = this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem();
        email.To.ShouldBe("on@example.test");
        email.Subject.ShouldContain("reported");
        email.Html.ShouldContain("/admin/gallery");
        email.Html.ShouldContain("GJ3001");
    }

    [Fact]
    public async Task A_report_with_no_active_recipient_sends_no_email()
    {
        var id = await this.SeedPhotoAsync();

        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Repeated_reports_from_the_same_ip_are_rate_limited()
    {
        var id = await this.SeedPhotoAsync();
        var client = this.CreateReporterClient();

        // RateLimiting.cs's own default for the Reports policy.
        for (var i = 0; i < 5; i++)
        {
            (await client.PostAsync($"/photos/{id}/report", null)).StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        var oneTooMany = await client.PostAsync($"/photos/{id}/report", null);

        oneTooMany.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
    }

    // Each test reports from its own forwarded IP so one test's reports never count against another's
    // rate-limit partition (see LoginRateLimitTests).
    private HttpClient CreateReporterClient()
    {
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{Interlocked.Increment(ref nextClientOctet)}, 127.0.0.1");
        return client;
    }

    private async Task<int> SeedPhotoAsync(string? ring = null)
    {
        var photo = new Photo { PhotoName = "reported.jpg", MetalRing = ring };
        await this.SeedAsync(db =>
        {
            db.Photos.Add(photo);
            return Task.CompletedTask;
        });
        return photo.Id;
    }

    private async Task<Photo> LoadAsync(int id)
    {
        using var scope = this.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        return await db.Photos.AsNoTracking().SingleAsync(p => p.Id == id);
    }
}
