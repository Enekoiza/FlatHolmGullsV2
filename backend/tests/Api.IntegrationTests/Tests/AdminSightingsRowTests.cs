namespace Api.IntegrationTests.Tests;

using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin;
using Domain.Entities;
using Shouldly;
using Xunit;

/// <summary>
/// The admin Sightings table's "envelope" action only shows when an observer's email is known,
/// so SightingRowDto has to expose the raw email separately from the display-friendly Observer
/// field (which falls back to the email only when no contact name is on file).
/// </summary>
public sealed class AdminSightingsRowTests : IntegrationTestBase
{
    private const string MetalRing = "GJROW001";

    public AdminSightingsRowTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task A_sighting_from_a_named_observer_exposes_both_the_display_name_and_the_email()
    {
        const string email = "jane@example.test";
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(MetalRing));
            db.EmailContacts.Add(new EmailContact { Address = email, Name = "Jane Observer" });
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, email: email));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var page = await client.GetFromJsonAsync<SightingsPageDto>("/admin/sightings");

        var row = page!.Items.ShouldHaveSingleItem();
        row.Observer.ShouldBe("Jane Observer");
        row.ObserverEmail.ShouldBe(email);
    }

    [Fact]
    public async Task A_sighting_from_an_email_with_no_contact_name_falls_back_to_the_email_for_display_but_still_exposes_it()
    {
        const string email = "noname@example.test";
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(MetalRing));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, email: email));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var page = await client.GetFromJsonAsync<SightingsPageDto>("/admin/sightings");

        var row = page!.Items.ShouldHaveSingleItem();
        row.Observer.ShouldBe(email);
        row.ObserverEmail.ShouldBe(email);
    }

    [Fact]
    public async Task An_anonymous_sighting_has_no_observer_email()
    {
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(MetalRing));
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, email: null));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var page = await client.GetFromJsonAsync<SightingsPageDto>("/admin/sightings");

        var row = page!.Items.ShouldHaveSingleItem();
        row.ObserverEmail.ShouldBeNull();
    }

    [Fact]
    public async Task Deleting_the_observer_clears_the_email_from_their_past_sightings()
    {
        const string email = "toremove@example.test";
        await this.SeedAsync(async db =>
        {
            db.Birds.Add(SeedData.Bird(MetalRing));
            db.EmailContacts.Add(new EmailContact { Address = email, Name = "To Remove" });
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting(MetalRing, email: email));
        });

        var client = await this.CreateAuthenticatedClientAsync();
        (await client.DeleteAsync($"/admin/observers/{Uri.EscapeDataString(email)}")).EnsureSuccessStatusCode();

        var page = await client.GetFromJsonAsync<SightingsPageDto>("/admin/sightings");

        var row = page!.Items.ShouldHaveSingleItem();
        row.ObserverEmail.ShouldBeNull();
    }
}
