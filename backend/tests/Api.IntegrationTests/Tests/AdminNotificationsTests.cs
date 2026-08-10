namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin.Notifications;
using Domain.Entities;
using Domain.Enums;
using Shouldly;
using Xunit;

/// <summary>The notification bell's list of unread admin notifications (see NotificationsQueryHandler).</summary>
public sealed class AdminNotificationsTests : IntegrationTestBase
{
    public AdminNotificationsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task The_notification_list_is_capped_but_the_total_reflects_every_unread_row()
    {
        // If an admin never clears the bell, this list otherwise grows unbounded — every other
        // admin listing endpoint is already capped. Total must stay the real unread count so the
        // badge doesn't undercount once there are more than the page cap.
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJNOTIF01"));
            for (var i = 0; i < 205; i++)
            {
                db.Notifications.Add(new Notification
                {
                    Type = NotificationType.BirdReportedDead,
                    MetalRing = "GJNOTIF01",
                    Ring = "GJNOTIF01",
                    CreatedTs = this.Factory.Clock.UtcNow.AddMinutes(-i),
                });
            }
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var response = await client.GetFromJsonAsync<NotificationsResponse>("/admin/notifications");

        response!.Notifications.Count.ShouldBe(200);
        response.Total.ShouldBe(205);
    }
}
