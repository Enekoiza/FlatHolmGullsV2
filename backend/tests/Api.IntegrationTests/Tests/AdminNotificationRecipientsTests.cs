namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Application.Features.Admin.NotificationRecipients;
using Domain.Entities;
using Shouldly;
using Xunit;

public sealed class AdminNotificationRecipientsTests : IntegrationTestBase
{
    public AdminNotificationRecipientsTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Listing_recipients_without_a_token_returns_401()
    {
        var client = this.CreateClient();

        var response = await client.GetAsync("/admin/notification-recipients");

        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Listing_recipients_returns_seeded_rows_newest_first()
    {
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "older@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow.AddMinutes(-5),
            });
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "newer@example.test", IsActive = false, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var recipients = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");

        recipients!.Count.ShouldBe(2);
        recipients[0].Email.ShouldBe("newer@example.test");
        recipients[0].IsActive.ShouldBeFalse();
        recipients[1].Email.ShouldBe("older@example.test");
    }

    [Fact]
    public async Task Adding_a_recipient_returns_201_and_it_appears_in_the_list()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/notification-recipients", new AddNotificationRecipientRequest("new@example.test"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var created = await response.Content.ReadFromJsonAsync<NotificationRecipientDto>();
        created!.Email.ShouldBe("new@example.test");
        created.IsActive.ShouldBeTrue();

        var recipients = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");
        recipients!.ShouldContain(r => r.Email == "new@example.test");
    }

    [Fact]
    public async Task Adding_a_duplicate_recipient_returns_400_with_recipient_already_exists()
    {
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "dupe@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/notification-recipients", new AddNotificationRecipientRequest("dupe@example.test"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("recipient_already_exists");
    }

    [Fact]
    public async Task Two_concurrent_adds_for_the_same_email_never_500()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        // Both requests pass the pre-check (AnyAsync) before either commits, so the second
        // SaveChangesAsync trips the unique index — must be translated to the same friendly
        // 400 the sequential-duplicate path gives, not an unhandled 500.
        var first = client.PostAsJsonAsync(
            "/admin/notification-recipients", new AddNotificationRecipientRequest("racer@example.test"));
        var second = client.PostAsJsonAsync(
            "/admin/notification-recipients", new AddNotificationRecipientRequest("racer@example.test"));
        var responses = await Task.WhenAll(first, second);

        responses.ShouldContain(r => r.StatusCode == HttpStatusCode.Created);
        responses.ShouldContain(r => r.StatusCode == HttpStatusCode.BadRequest);
        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created || r.StatusCode == HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Adding_a_malformed_email_returns_400_with_validation_failed()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsJsonAsync(
            "/admin/notification-recipients", new AddNotificationRecipientRequest("not-an-email"));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("validation_failed");
    }

    [Fact]
    public async Task Disabling_a_recipient_updates_its_active_state()
    {
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "toggle@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = await this.CreateAuthenticatedClientAsync();
        var seeded = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");
        var id = seeded!.Single(r => r.Email == "toggle@example.test").Id;

        var response = await client.PutAsJsonAsync(
            $"/admin/notification-recipients/{id}/active", new SetNotificationRecipientActiveRequest(false));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var recipients = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");
        recipients!.Single(r => r.Id == id).IsActive.ShouldBeFalse();
    }

    [Fact]
    public async Task Toggling_an_unknown_recipient_returns_204_and_does_nothing()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PutAsJsonAsync(
            "/admin/notification-recipients/999999/active", new SetNotificationRecipientActiveRequest(true));

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Deleting_a_recipient_removes_it_from_the_list()
    {
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "removeme@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = await this.CreateAuthenticatedClientAsync();
        var seeded = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");
        var id = seeded!.Single(r => r.Email == "removeme@example.test").Id;

        var response = await client.DeleteAsync($"/admin/notification-recipients/{id}");

        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        var recipients = await client.GetFromJsonAsync<List<NotificationRecipientDto>>("/admin/notification-recipients");
        recipients!.ShouldNotContain(r => r.Id == id);
    }

    [Fact]
    public async Task Deleting_an_unknown_recipient_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.DeleteAsync("/admin/notification-recipients/999999");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
