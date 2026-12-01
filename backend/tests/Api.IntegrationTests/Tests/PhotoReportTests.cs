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
    public async Task Reporting_a_hidden_photo_returns_404_without_counting_or_emailing()
    {
        var id = await this.SeedPhotoAsync(isHidden: true);
        await this.SeedRecipientAsync();

        var response = await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var photo = await this.LoadAsync(id);
        photo.ReportCount.ShouldBe(0);
        photo.LastReportedAt.ShouldBeNull();
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task Reporting_a_hidden_photo_reported_recently_returns_404_and_leaves_the_count_alone()
    {
        var id = await this.SeedPhotoAsync(reportCount: 2, isHidden: true, lastReportedAt: this.Factory.Clock.UtcNow);

        var response = await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await this.LoadAsync(id)).ReportCount.ShouldBe(2);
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

    [Fact]
    public async Task Concurrent_reports_of_the_same_photo_are_all_counted()
    {
        var id = await this.SeedPhotoAsync();
        var clients = Enumerable.Range(0, 10).Select(_ => this.CreateReporterClient()).ToList();

        var responses = await Task.WhenAll(clients.Select(c => c.PostAsync($"/photos/{id}/report", null)));

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.NoContent);
        (await this.LoadAsync(id)).ReportCount.ShouldBe(10);
    }

    [Fact]
    public async Task The_report_email_shows_the_count_including_this_report()
    {
        var id = await this.SeedPhotoAsync(reportCount: 3);
        await this.SeedRecipientAsync();

        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        var email = this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem();
        email.Html.ShouldContain(">4</td>");
    }

    [Fact]
    public async Task A_second_report_within_the_hour_is_counted_but_sends_no_new_email()
    {
        var id = await this.SeedPhotoAsync();
        await this.SeedRecipientAsync();

        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);
        this.Factory.Clock.UtcNow += TimeSpan.FromMinutes(30);
        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        var photo = await this.LoadAsync(id);
        photo.ReportCount.ShouldBe(2);
        photo.LastReportedAt.ShouldBe(this.Factory.Clock.UtcNow);
        this.Factory.EmailQueue.Enqueued.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task A_report_an_hour_or_more_after_the_previous_one_emails_again()
    {
        var id = await this.SeedPhotoAsync();
        await this.SeedRecipientAsync();

        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);
        this.Factory.Clock.UtcNow += TimeSpan.FromHours(1);
        await this.CreateReporterClient().PostAsync($"/photos/{id}/report", null);

        this.Factory.EmailQueue.Enqueued.Count.ShouldBe(2);
        (await this.LoadAsync(id)).ReportCount.ShouldBe(2);
    }

    // Each test reports from its own forwarded IP so one test's reports never count against another's
    // rate-limit partition (see LoginRateLimitTests).
    private HttpClient CreateReporterClient()
    {
        var client = this.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-For", $"203.0.113.{Interlocked.Increment(ref nextClientOctet)}, 127.0.0.1");
        return client;
    }

    private Task SeedRecipientAsync() => this.SeedAsync(db =>
    {
        db.AdminNotificationRecipients.Add(new AdminNotificationRecipient { Email = "on@example.test", IsActive = true });
        return Task.CompletedTask;
    });

    private async Task<int> SeedPhotoAsync(
        string? ring = null, int reportCount = 0, bool isHidden = false, DateTime? lastReportedAt = null)
    {
        var photo = new Photo
        {
            PhotoName = "reported.jpg",
            MetalRing = ring,
            ReportCount = reportCount,
            IsHidden = isHidden,
            LastReportedAt = lastReportedAt,
        };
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
