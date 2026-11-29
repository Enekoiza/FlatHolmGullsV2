namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Api.Endpoints;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Features.Admin.Birds;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

/// <summary>
/// The admin Data Manipulation tab lets an admin correct a bird's biological/observational data
/// (species, alive/dead, age, ring colour, colour ring code, etc.) without touching the metal
/// ring — its identity — and every change must be captured in the audit log with the
/// before/after values.
/// </summary>
public sealed class AdminBirdEditTests : IntegrationTestBase
{
    public AdminBirdEditTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Searching_by_metal_ring_finds_the_bird()
    {
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird(metalRing: "GJ7001", colourRingCode: "J71", colourRingColour: "White")); return Task.CompletedTask; });

        var client = await this.CreateAuthenticatedClientAsync();
        var results = await client.GetFromJsonAsync<List<AdminBirdDto>>("/admin/birds?search=GJ7001");

        var bird = results!.ShouldHaveSingleItem();
        bird.MetalRing.ShouldBe("GJ7001");
    }

    [Theory]
    [InlineData("F:J72")]
    [InlineData("J72")]
    public async Task Searching_by_colour_ring_code_finds_the_bird_with_or_without_the_scheme_prefix(string search)
    {
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird(metalRing: "GJ7002", colourRingCode: "J72", colourRingColour: "White")); return Task.CompletedTask; });

        var client = await this.CreateAuthenticatedClientAsync();
        var results = await client.GetFromJsonAsync<List<AdminBirdDto>>($"/admin/birds?search={Uri.EscapeDataString(search)}");

        var bird = results!.ShouldHaveSingleItem();
        bird.MetalRing.ShouldBe("GJ7002");
    }

    [Fact]
    public async Task Searching_a_reused_colour_ring_returns_every_matching_bird_most_recent_first()
    {
        var older = new DateTime(2018, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var newer = new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        await this.SeedAsync(db =>
        {
            // The same colour ring, reused on a later bird once the earlier one retired/died —
            // the search has to surface both so the admin can pick the right one.
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7008A", colourRingCode: "J78", colourRingColour: "White", ts: older));
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7008B", colourRingCode: "J78", colourRingColour: "White", ts: newer));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var results = await client.GetFromJsonAsync<List<AdminBirdDto>>("/admin/birds?search=J78");

        results!.Count.ShouldBe(2);
        results[0].MetalRing.ShouldBe("GJ7008B");
        results[1].MetalRing.ShouldBe("GJ7008A");
    }

    [Fact]
    public async Task Searching_for_a_ring_that_does_not_exist_returns_an_empty_list_not_a_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/birds?search=NOSUCHRING");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var results = await response.Content.ReadFromJsonAsync<List<AdminBirdDto>>();
        results.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("x")]
    public async Task Searching_with_too_short_a_term_is_rejected(string search)
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync($"/admin/birds?search={Uri.EscapeDataString(search)}");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Getting_a_bird_by_metal_ring_returns_its_current_status()
    {
        await this.SeedAsync(db =>
        {
            var bird = SeedData.Bird(metalRing: "GJ7022", colourRingCode: "K22", colourRingColour: "White", alive: false);
            bird.AliveManualOverride = true;
            bird.AliveOverrideSetUtc = this.Factory.Clock.UtcNow;
            db.Birds.Add(bird);
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<AdminBirdDto>("/admin/birds/GJ7022");

        result!.MetalRing.ShouldBe("GJ7022");
        result.Alive.ShouldBeFalse();
        result.AliveManualOverride.ShouldBeTrue();
        result.AliveOverrideSetUtc.ShouldNotBeNull();
    }

    [Fact]
    public async Task Getting_a_bird_matches_its_metal_ring_exactly()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7021", colourRingCode: "K21", colourRingColour: "White", alive: true));
            // A longer ring containing the requested one, newer so a substring search would list it first.
            db.Birds.Add(SeedData.Bird(
                metalRing: "GJ70210",
                colourRingCode: "K23",
                colourRingColour: "White",
                alive: false,
                ts: new DateTime(2022, 1, 1, 0, 0, 0, DateTimeKind.Utc)));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var result = await client.GetFromJsonAsync<AdminBirdDto>("/admin/birds/GJ7021");

        result!.MetalRing.ShouldBe("GJ7021");
        result.Alive.ShouldBeTrue();
    }

    [Fact]
    public async Task Getting_an_unknown_metal_ring_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.GetAsync("/admin/birds/DOES-NOT-EXIST");

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Updating_a_bird_changes_species_alive_status_and_age()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7003", colourRingCode: "J73", colourRingColour: "White", specie: "Herring Gull", alive: true));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(
            Sex: "Male",
            Specie: "Lesser Black-backed Gull",
            Alive: false,
            Age: "Adult",
            ColourRingPosition: "Right-below",
            ColourRingCode: "J73",
            ColourRingColour: "White",
            Latitude: 51.5m,
            Longitude: -3.2m,
            GridRef: "ST123456",
            PlaceName: "Somewhere",
            RingedDateUtc: new DateTime(2020, 5, 1, 0, 0, 0, DateTimeKind.Utc));

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7003", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.Specie.ShouldBe("Lesser Black-backed Gull");
        updated.Alive.ShouldBeFalse();
        updated.Age.ShouldBe("Adult");

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7003");
        bird.Specie.ShouldBe("Lesser Black-backed Gull");
        bird.Alive.ShouldBeFalse();
        bird.Age.ShouldBe("Adult");
    }

    [Fact]
    public async Task Updating_a_bird_trims_the_ring_colour()
    {
        // Untrimmed whitespace would break every exact-equality colour match elsewhere
        // (sighting submission/lookup resolution, the email disambiguation link).
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7016", colourRingCode: "J95", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, "J95", " Red ", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7016", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.ColourRingColour.ShouldBe("Red");
    }

    [Fact]
    public async Task Updating_a_bird_never_changes_its_metal_ring()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7004", colourRingCode: "J74", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest("Female", "Herring Gull", true, "Adult", "Left-below", "J74", "White", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7004", request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7004");
        bird.MetalRing.ShouldBe("GJ7004");
    }

    [Fact]
    public async Task Updating_a_bird_can_correct_its_colour_ring_colour()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7013", colourRingCode: "J83", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest("Female", "Herring Gull", true, "Adult", "Left-below", "J83", "Orange", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7013", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.ColourRingColour.ShouldBe("Orange");

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7013");
        bird.ColourRingColour.ShouldBe("Orange");
        bird.ColourRingCode.ShouldBe("J83");
    }

    [Fact]
    public async Task Updating_a_bird_can_correct_its_colour_ring_code_and_normalizes_it_to_upper_case()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7014", colourRingCode: "J84", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest("Female", "Herring Gull", true, "Adult", "Left-below", "f:j99", "White", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7014", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.ColourRingCode.ShouldBe("F:J99");

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7014");
        bird.ColourRingCode.ShouldBe("F:J99");
    }

    [Fact]
    public async Task Updating_a_bird_with_a_malformed_colour_ring_code_is_rejected()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7015", colourRingCode: "J85", colourRingColour: "White"));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, "not-a-valid-code!", null, null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7015", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7015");
        bird.ColourRingCode.ShouldBe("J85");
    }

    [Fact]
    public async Task Updating_an_unknown_metal_ring_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, null, null, null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/DOES-NOT-EXIST", request);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Updating_a_bird_with_a_species_over_the_column_limit_is_rejected()
    {
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird(metalRing: "GJ7005", colourRingCode: "J75", colourRingColour: "White")); return Task.CompletedTask; });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, new string('X', 51), true, null, null, null, null, null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7005", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Updating_a_bird_writes_an_audit_entry_with_the_before_and_after_values()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7006", colourRingCode: "J76", colourRingColour: "White", specie: "Herring Gull", alive: true));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Age is left untouched (matches what SeedData.Bird already has: null) — it must not
        // show up in the diff alongside the two fields that actually changed.
        var request = new UpdateBirdRequest(
            Sex: "Unknown", Specie: "Lesser Black-backed Gull", Alive: false, Age: null,
            ColourRingPosition: null, ColourRingCode: "J76", ColourRingColour: "White", Latitude: null, Longitude: null, GridRef: null, PlaceName: null,
            RingedDateUtc: new DateTime(2020, 6, 1, 0, 0, 0, DateTimeKind.Utc));

        (await client.PutAsJsonAsync("/admin/birds/GJ7006", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var entry = await dbContext.AuditLogs.SingleAsync(a => a.Type == "DataChange");

        entry.Message.ShouldNotBeNull();
        using var doc = JsonDocument.Parse(entry.Message!);
        var root = doc.RootElement;

        root.GetProperty("MetalRing").GetString().ShouldBe("GJ7006");

        var changes = root.GetProperty("Changes");
        changes.GetProperty("Specie").GetProperty("Before").GetString().ShouldBe("Herring Gull");
        changes.GetProperty("Specie").GetProperty("After").GetString().ShouldBe("Lesser Black-backed Gull");
        changes.GetProperty("Alive").GetProperty("Before").GetBoolean().ShouldBeTrue();
        changes.GetProperty("Alive").GetProperty("After").GetBoolean().ShouldBeFalse();

        // Untouched fields must not appear in the diff at all.
        changes.TryGetProperty("Age", out _).ShouldBeFalse();
        changes.TryGetProperty("Sex", out _).ShouldBeFalse();
        changes.TryGetProperty("MetalRing", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task An_admin_marking_a_bird_dead_blocks_a_later_public_report_of_it_as_alive()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7009", colourRingCode: "J79", colourRingColour: "White", specie: "Herring Gull", alive: true));
            return Task.CompletedTask;
        });

        var admin = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest("Unknown", "Herring Gull", false, null, null, "J79", "White", null, null, null, null, null);
        (await admin.PutAsJsonAsync("/admin/birds/GJ7009", request)).EnsureSuccessStatusCode();

        var anonymous = this.CreateClient();
        var form = new MultipartFormDataContent
        {
            { new StringContent("F:J79"), "ColourRingCode" },
            { new StringContent("White"), "RingColour" },
            { new StringContent("Alive"), "Status" },
            { new StringContent("HerringGull"), "Species" },
            { new StringContent(this.Factory.Clock.UtcNow.ToString("yyyy-MM-dd")), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
        };

        var response = await anonymous.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe((HttpStatusCode)422);
    }

    [Fact]
    public async Task Clearing_a_text_field_to_blank_stores_it_as_null()
    {
        await this.SeedAsync(db =>
        {
            var bird = SeedData.Bird(metalRing: "GJ7010", colourRingCode: "J80", colourRingColour: "White");
            bird.PlaceName = "Somewhere";
            bird.GridRef = "ST111111";
            db.Birds.Add(bird);
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, "J80", "White", null, null, null, null, null);

        (await client.PutAsJsonAsync("/admin/birds/GJ7010", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7010");
        bird.PlaceName.ShouldBeNull();
        bird.GridRef.ShouldBeNull();
    }

    [Fact]
    public async Task Updating_a_bird_with_an_out_of_range_latitude_is_rejected()
    {
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird(metalRing: "GJ7011", colourRingCode: "J81", colourRingColour: "White")); return Task.CompletedTask; });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, null, null, 91m, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7011", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Updating_a_bird_with_a_ringing_date_in_the_future_is_rejected()
    {
        await this.SeedAsync(db => { db.Birds.Add(SeedData.Bird(metalRing: "GJ7012", colourRingCode: "J82", colourRingColour: "White")); return Task.CompletedTask; });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, true, null, null, null, null, null, null, null, null, this.Factory.Clock.UtcNow.AddDays(10));

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7012", request);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Saving_a_bird_with_no_actual_changes_writes_no_audit_entry()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7007", colourRingCode: "J77", colourRingColour: "White", specie: "Herring Gull", alive: true));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Exactly the values SeedData.Bird already sets (Sex: "Unknown", Ts: 2020-06-01, the
        // rest null) — a save with no real edits should not be distinguishable from a no-op.
        var request = new UpdateBirdRequest(
            Sex: "Unknown",
            Specie: "Herring Gull",
            Alive: true,
            Age: null,
            ColourRingPosition: null,
            ColourRingCode: "J77",
            ColourRingColour: "White",
            Latitude: null,
            Longitude: null,
            GridRef: null,
            PlaceName: null,
            RingedDateUtc: new DateTime(2020, 6, 1, 0, 0, 0, DateTimeKind.Utc));

        (await client.PutAsJsonAsync("/admin/birds/GJ7007", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        (await dbContext.AuditLogs.AnyAsync(a => a.Type == "DataChange")).ShouldBeFalse();
    }

    [Fact]
    public async Task Changing_alive_by_hand_marks_it_as_a_manual_override()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7017", colourRingCode: "J96", colourRingColour: "White", alive: true));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        var request = new UpdateBirdRequest(null, null, false, null, null, "J96", "White", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7017", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.AliveManualOverride.ShouldBeTrue();
        updated.AliveOverrideSetUtc.ShouldNotBeNull();
    }

    [Fact]
    public async Task Resaving_a_bird_without_changing_alive_does_not_set_an_override()
    {
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing: "GJ7018", colourRingCode: "J97", colourRingColour: "White", specie: "Herring Gull", alive: true));
            return Task.CompletedTask;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Same Alive value as seeded (true) — only Specie actually changes.
        var request = new UpdateBirdRequest(null, "Lesser Black-backed Gull", true, null, null, "J97", "White", null, null, null, null, null);

        var response = await client.PutAsJsonAsync("/admin/birds/GJ7018", request);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.AliveManualOverride.ShouldBeFalse();
        updated.AliveOverrideSetUtc.ShouldBeNull();
    }

    [Fact]
    public async Task A_manual_alive_override_survives_a_spotlog_reconciliation_that_would_otherwise_flip_it()
    {
        var otherSpotId = 0;
        await this.SeedAsync(async db =>
        {
            // The admin has manually set this bird to Dead, even though its spotlogs would
            // otherwise derive Alive (most recent sighting says alive).
            var bird = SeedData.Bird(metalRing: "GJ7019", colourRingCode: "J98", colourRingColour: "White", alive: false);
            bird.AliveManualOverride = true;
            bird.AliveOverrideSetUtc = this.Factory.Clock.UtcNow;
            db.Birds.Add(bird);
            db.Spotlogs.Add(SeedData.Sighting("GJ7019", ts: new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true));
            var other = SeedData.Sighting("GJ7019", ts: new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true);
            db.Spotlogs.Add(other);
            await db.SaveChangesAsync();
            otherSpotId = other.SpotId;
        });

        var client = await this.CreateAuthenticatedClientAsync();
        // Editing this sighting's notes (not IsAlive) still triggers reconciliation for its ring —
        // the override must hold even though the latest spotlog clearly says "alive".
        var request = new Api.Endpoints.UpdateSpotlogRequest(
            new DateTime(2025, 2, 1, 0, 0, 0, DateTimeKind.Utc), null, 51.38m, -3.13m, null, null, "Flat Holm", null, "Edited notes", true);

        (await client.PutAsJsonAsync($"/admin/spotlogs/{otherSpotId}", request)).EnsureSuccessStatusCode();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7019");
        bird.Alive.ShouldBeFalse();
        bird.AliveManualOverride.ShouldBeTrue();
    }

    [Fact]
    public async Task Clearing_the_alive_override_hands_control_back_to_the_latest_spotlog()
    {
        await this.SeedAsync(async db =>
        {
            var bird = SeedData.Bird(metalRing: "GJ7020", colourRingCode: "J99", colourRingColour: "White", alive: false);
            bird.AliveManualOverride = true;
            bird.AliveOverrideSetUtc = this.Factory.Clock.UtcNow;
            db.Birds.Add(bird);
            await db.SaveChangesAsync();
            db.Spotlogs.Add(SeedData.Sighting("GJ7020", ts: new DateTime(2025, 3, 1, 0, 0, 0, DateTimeKind.Utc), isAlive: true));
        });

        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync("/admin/birds/GJ7020/alive-override/clear", null);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var updated = await response.Content.ReadFromJsonAsync<AdminBirdDto>();
        updated!.AliveManualOverride.ShouldBeFalse();
        updated.AliveOverrideSetUtc.ShouldBeNull();
        updated.Alive.ShouldBeTrue();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.AsNoTracking().SingleAsync(b => b.MetalRing == "GJ7020");
        bird.Alive.ShouldBeTrue();
        bird.AliveManualOverride.ShouldBeFalse();
    }

    [Fact]
    public async Task Clearing_the_alive_override_for_an_unknown_bird_returns_404()
    {
        var client = await this.CreateAuthenticatedClientAsync();

        var response = await client.PostAsync("/admin/birds/DOES-NOT-EXIST/alive-override/clear", null);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}
