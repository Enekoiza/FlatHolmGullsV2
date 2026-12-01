namespace Api.IntegrationTests.Tests;

using System.Net;
using System.Net.Http.Json;
using Api.IntegrationTests.Harness;
using Api.IntegrationTests.Support;
using Application.Abstractions;
using Application.Features.Sightings.Submit;
using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

public sealed class SubmitSightingTests : IntegrationTestBase
{
    public SubmitSightingTests(FlatHolmGullsWebAppFactory factory) : base(factory)
    {
    }

    [Fact]
    public async Task Valid_submission_creates_a_spotlog_row_and_returns_201()
    {
        await this.SeedBirdAsync(metalRing: "GJ0001", colourRingCode: "F:J64", colourRingColour: "Orange");
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J64", ringColour: "Orange"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var raw = await response.Content.ReadAsStringAsync();
        raw.ShouldNotContain("GJ0001");
        var body = System.Text.Json.JsonSerializer.Deserialize<SubmitSightingResponse>(
            raw, new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web));
        body!.PublicId.ShouldNotBeNullOrWhiteSpace();

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var stored = await dbContext.Spotlogs.SingleAsync(s => s.SpotId == body.SpotId);
        stored.MetalRing.ShouldBe("GJ0001");
        stored.IsAlive.ShouldBeTrue();
    }

    [Fact]
    public async Task Submitting_a_digit_letter_letter_colour_ring_code_is_accepted()
    {
        await this.SeedBirdAsync(metalRing: "GJ0011", colourRingCode: "6JK", colourRingColour: "White");
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "6JK", ringColour: "White"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Submitting_an_unknown_colour_ring_returns_422_with_colour_ring_not_found()
    {
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:X99", ringColour: "Orange"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("colour_ring_not_found");
    }

    [Fact]
    public async Task Submitting_a_colour_ring_for_a_bird_with_no_recorded_colour_returns_422_with_colour_ring_not_found()
    {
        // Legacy data: a colour ring code with no ColourRingColour on record isn't identifiable
        // as a colour ring — a submission for it must be rejected exactly like an unknown ring,
        // even though the code itself matches a real bird.
        await this.SeedAsync(db =>
        {
            var bird = SeedData.Bird(metalRing: "GJ0012", colourRingCode: "Z77", colourRingColour: "Orange");
            bird.ColourRingColour = null;
            db.Birds.Add(bird);
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "Z77", ringColour: "Orange"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("colour_ring_not_found");
    }

    [Fact]
    public async Task Submitting_the_wrong_species_for_a_known_bird_returns_422_with_species_mismatch()
    {
        await this.SeedBirdAsync(metalRing: "GJ0002", colourRingCode: "F:J65", colourRingColour: "Orange", specie: "Lesser Black-backed Gull");
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J65", ringColour: "Orange", species: "HerringGull"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("species_mismatch");
    }

    [Fact]
    public async Task Reporting_a_dead_bird_as_alive_returns_422_with_bird_marked_dead()
    {
        await this.SeedBirdAsync(metalRing: "GJ0003", colourRingCode: "F:J66", colourRingColour: "Orange", alive: false);
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J66", ringColour: "Orange", status: "Alive"));

        response.StatusCode.ShouldBe((HttpStatusCode)422);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!["code"].ToString().ShouldBe("bird_marked_dead");
    }

    [Fact]
    public async Task Unknown_ring_message_names_the_code_and_colour()
    {
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:X99", ringColour: "Orange"));

        (await DetailOf(response)).ShouldBe(
            "No Orange ring with code F:X99 was found. Check the code and the ring colour.");
    }

    [Fact]
    public async Task Species_mismatch_message_names_the_recorded_species()
    {
        await this.SeedBirdAsync(metalRing: "GJ0015", colourRingCode: "F:J64", colourRingColour: "Orange");
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "J64", ringColour: "Orange", species: "LesserBlackBackedGull"));

        (await DetailOf(response)).ShouldBe(
            "Ring F:J64 belongs to a Herring Gull, not a Lesser Black-backed Gull. Change the species.");
    }

    [Fact]
    public async Task Dead_bird_message_names_the_ring()
    {
        await this.SeedBirdAsync(metalRing: "GJ0016", colourRingCode: "F:J66", colourRingColour: "Orange", alive: false);
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J66", ringColour: "Orange"));

        (await DetailOf(response)).ShouldBe("Ring F:J66 is recorded as dead, so it cannot be reported as alive.");
    }

    private static async Task<string?> DetailOf(HttpResponseMessage response)
    {
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        return problem!["detail"].ToString();
    }

    [Fact]
    public async Task Submitting_a_future_date_returns_400_with_validation_errors()
    {
        await this.SeedBirdAsync(metalRing: "GJ0004", colourRingCode: "F:J67", colourRingColour: "Orange");
        var client = this.CreateClient();

        // The validator checks DateOnly.FromDateTime(DateTime.UtcNow) directly, not the
        // injectable clock, so the future date has to be relative to real wall-clock time.
        var futureDate = DateTime.UtcNow.AddDays(10).ToString("yyyy-MM-dd");
        var response = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J67", ringColour: "Orange", date: futureDate));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await response.Content.ReadFromJsonAsync<Dictionary<string, object>>();
        problem!.ShouldContainKey("errors");
    }

    [Fact]
    public async Task Two_concurrent_submissions_for_the_same_ring_and_email_both_succeed()
    {
        await this.SeedBirdAsync(metalRing: "GJ0005", colourRingCode: "F:J68", colourRingColour: "Orange");
        var client = this.CreateClient();
        const string email = "racer@example.test";

        var first = client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J68", ringColour: "Orange", email: email, notifyOnFutureSightings: true));
        var second = client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J68", ringColour: "Orange", email: email, notifyOnFutureSightings: true));
        var responses = await Task.WhenAll(first, second);

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var spotlogCount = await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJ0005");
        spotlogCount.ShouldBe(2);
        var subscriberCount = await dbContext.RingSubscribers.CountAsync(r => r.MetalRing == "GJ0005" && r.Email == email);
        subscriberCount.ShouldBe(1);
    }

    [Fact]
    public async Task Photo_storage_failing_partway_through_leaves_no_spotlog_behind()
    {
        await this.SeedBirdAsync(metalRing: "GJ0006", colourRingCode: "F:J70", colourRingColour: "Orange");
        this.Factory.PhotoStorage.FailOnCall = 2;
        var client = this.CreateClient();

        var form = BuildForm(colourRingCode: "F:J70", ringColour: "Orange");
        form.Add(JpegContent(), "Photos", "one.jpg");
        form.Add(JpegContent(), "Photos", "two.jpg");

        var response = await client.PostAsync("/sightings", form);

        response.StatusCode.ShouldBe(HttpStatusCode.InternalServerError);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var spotlogCount = await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJ0006");
        spotlogCount.ShouldBe(0);
    }

    [Fact]
    public async Task Submitting_a_sighting_emails_every_active_admin_recipient_but_not_inactive_ones()
    {
        await this.SeedBirdAsync(metalRing: "GJ0007", colourRingCode: "F:J71", colourRingColour: "Orange");
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "active-admin@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "disabled-admin@example.test", IsActive = false, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J71", ringColour: "Orange"));
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var toAddresses = this.Factory.EmailQueue.Enqueued.Select(m => m.To).ToList();
        toAddresses.ShouldContain("active-admin@example.test");
        toAddresses.ShouldNotContain("disabled-admin@example.test");
    }

    [Fact]
    public async Task Submitting_a_sighting_with_no_admin_recipients_configured_enqueues_no_admin_email()
    {
        await this.SeedBirdAsync(metalRing: "GJ0008", colourRingCode: "F:J72", colourRingColour: "Orange");
        var client = this.CreateClient();

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J72", ringColour: "Orange"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        this.Factory.EmailQueue.Enqueued.ShouldBeEmpty();
    }

    [Fact]
    public async Task A_sighting_that_kills_the_gull_sends_exactly_one_death_flagged_admin_email()
    {
        await this.SeedBirdAsync(metalRing: "GJ0009", colourRingCode: "F:J73", colourRingColour: "Orange");
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "watcher@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J73", ringColour: "Orange", status: "Dead"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var adminEmails = this.Factory.EmailQueue.Enqueued.Where(m => m.To == "watcher@example.test").ToList();
        adminEmails.Count.ShouldBe(1);
        adminEmails[0].Subject.ShouldContain("DEAD");
        adminEmails[0].Html.ShouldContain("Dead");
    }

    [Fact]
    public async Task The_admin_email_body_contains_the_sighting_summary_fields()
    {
        await this.SeedBirdAsync(metalRing: "GJ0010", colourRingCode: "F:J74", colourRingColour: "Orange");
        await this.SeedAsync(db =>
        {
            db.AdminNotificationRecipients.Add(new AdminNotificationRecipient
            {
                Email = "summary@example.test", IsActive = true, CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();
        var form = BuildForm(colourRingCode: "F:J74", ringColour: "Orange", email: "observer@example.test");
        form.Add(new StringContent("A note about the sighting"), "Notes");
        form.Add(new StringContent("Jane Observer"), "ObserverName");

        var response = await client.PostAsync("/sightings", form);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);

        var email = this.Factory.EmailQueue.Enqueued.Single(m => m.To == "summary@example.test");
        email.Html.ShouldContain("Herring Gull");
        email.Html.ShouldContain("Jane Observer");
        email.Html.ShouldContain("observer@example.test");
        email.Html.ShouldContain("A note about the sighting");
    }

    [Fact]
    public async Task Subscriber_email_html_escapes_the_ring_display_value()
    {
        // ColourRingColour/ColourRingCode come from admin CSV/XLSX import with only a length
        // check (ColourRingParser.cs), not a character restriction, so a crafted value could
        // inject markup into this email if it isn't encoded.
        const string metalRing = "GJESCAPE";
        const string colourRingColour = "<b>Evil</b>";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, "R99", colourRingColour));
            db.RingSubscribers.Add(new RingSubscriber
            {
                MetalRing = metalRing,
                Email = "subscriber@example.test",
                IsActive = true,
                CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "R99", ringColour: colourRingColour, email: "someone-else@example.test"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        var email = this.Factory.EmailQueue.Enqueued.Single(m => m.To == "subscriber@example.test");
        email.Html.ShouldContain("&lt;b&gt;Evil&lt;/b&gt;");
        email.Html.ShouldNotContain("<b>Evil</b>");
    }

    [Fact]
    public async Task Subscriber_email_includes_an_unsubscribe_link_with_their_preference_token()
    {
        await this.SeedBirdAsync(metalRing: "GJ0013", colourRingCode: "F:J76", colourRingColour: "Orange");
        var client = this.CreateClient();
        const string subscriberEmail = "follower@example.test";

        var subscribeResponse = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:J76", ringColour: "Orange", email: subscriberEmail, notifyOnFutureSightings: true));
        subscribeResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        string token;
        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            token = await dbContext.EmailPreferenceTokens.Where(t => t.Email == subscriberEmail).Select(t => t.Token).SingleAsync();
        }

        this.Factory.EmailQueue.Enqueued.Clear();

        var secondResponse = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J76", ringColour: "Orange"));
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var email = this.Factory.EmailQueue.Enqueued.Single(m => m.To == subscriberEmail);
        email.Html.ShouldContain($"/unsubscribe/{token}");
    }

    [Fact]
    public async Task Subscriber_without_a_preference_token_still_gets_an_unsubscribe_link()
    {
        const string metalRing = "GJ0017";
        const string subscriberEmail = "legacy@example.test";
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, "F:J77", "Orange"));
            db.RingSubscribers.Add(new RingSubscriber
            {
                MetalRing = metalRing,
                Email = subscriberEmail,
                IsActive = true,
                CreatedTs = this.Factory.Clock.UtcNow,
            });
            return Task.CompletedTask;
        });
        var client = this.CreateClient();

        var response = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J77", ringColour: "Orange", email: "someone-else@example.test"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var token = await dbContext.EmailPreferenceTokens.Where(t => t.Email == subscriberEmail).Select(t => t.Token).SingleAsync();
        var email = this.Factory.EmailQueue.Enqueued.Single(m => m.To == subscriberEmail);
        email.Html.ShouldContain($"/unsubscribe/{token}");
    }

    [Fact]
    public async Task App_submission_is_recorded_as_a_mobile_visit()
    {
        await this.SeedBirdAsync(metalRing: "GJ0018", colourRingCode: "F:J78", colourRingColour: "Orange");
        var client = this.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent", "FlatHolmGulls/1 CFNetwork/1568.100.1 Darwin/24.0.0");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.77, 127.0.0.1");

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J78", ringColour: "Orange"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var visitor = await dbContext.Visitors.Where(v => v.Ip == "203.0.113.77").SingleAsync();
        visitor.IsMobile.ShouldBeTrue();
        visitor.IsDataSubmitted.ShouldBeTrue();
    }

    [Fact]
    public async Task Desktop_submission_is_not_recorded_as_a_mobile_visit()
    {
        await this.SeedBirdAsync(metalRing: "GJ0019", colourRingCode: "F:J79", colourRingColour: "Orange");
        var client = this.CreateClient();
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36");
        client.DefaultRequestHeaders.Add("X-Forwarded-For", "203.0.113.78, 127.0.0.1");

        var response = await client.PostAsync("/sightings", BuildForm(colourRingCode: "F:J79", ringColour: "Orange"));

        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var visitor = await dbContext.Visitors.Where(v => v.Ip == "203.0.113.78").SingleAsync();
        visitor.IsMobile.ShouldBeFalse();
        visitor.IsDataSubmitted.ShouldBeTrue();
    }

    [Fact]
    public async Task Subscriber_email_links_to_the_bird_by_colour_ring_code_not_the_combined_display_label()
    {
        // Reproduces a reported bug: the "View this gull" button used DisplayRing's combined
        // "colour code" label (e.g. "Blue F:E11") as the search value, which /bird/:ring can't
        // resolve — it needs the bare code, with the colour as a disambiguator, matching how
        // the frontend's colour ring lookup works.
        await this.SeedBirdAsync(metalRing: "GJ0014", colourRingCode: "F:E11", colourRingColour: "Blue");
        var client = this.CreateClient();
        const string subscriberEmail = "watcher@example.test";

        var subscribeResponse = await client.PostAsync(
            "/sightings",
            BuildForm(colourRingCode: "F:E11", ringColour: "Blue", email: subscriberEmail, notifyOnFutureSightings: true));
        subscribeResponse.StatusCode.ShouldBe(HttpStatusCode.Created);
        this.Factory.EmailQueue.Enqueued.Clear();

        var secondResponse = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:E11", ringColour: "Blue"));
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        var email = this.Factory.EmailQueue.Enqueued.Single(m => m.To == subscriberEmail);
        email.Html.ShouldContain("/bird/F%3AE11?colour=Blue");
        email.Html.ShouldNotContain("Blue%20F%3AE11");
    }

    [Fact]
    public async Task Submitting_without_notify_flag_saves_the_email_but_does_not_subscribe_or_notify()
    {
        await this.SeedBirdAsync(metalRing: "GJ0012", colourRingCode: "F:J75", colourRingColour: "Orange");
        var client = this.CreateClient();
        const string email = "no-thanks@example.test";

        var firstForm = BuildForm(colourRingCode: "F:J75", ringColour: "Orange", email: email, notifyOnFutureSightings: false);
        firstForm.Add(new StringContent("No Thanks"), "ObserverName");
        var firstResponse = await client.PostAsync("/sightings", firstForm);
        firstResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        using (var scope = this.Factory.Services.CreateScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
            var subscribed = await dbContext.RingSubscribers.AnyAsync(r => r.MetalRing == "GJ0012" && r.Email == email);
            subscribed.ShouldBeFalse();
            var pairedContact = await dbContext.EmailContacts.AnyAsync(c => c.Address == email);
            pairedContact.ShouldBeTrue();
        }

        var secondResponse = await client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J75", ringColour: "Orange"));
        secondResponse.StatusCode.ShouldBe(HttpStatusCode.Created);

        this.Factory.EmailQueue.Enqueued.ShouldNotContain(m => m.To == email);
    }

    [Fact]
    public async Task Concurrent_death_and_resurrection_reports_never_leave_the_bird_alive()
    {
        // The bird starts alive with no prior sightings, so both requests see isMostRecent=true
        // before either commits. Without the row lock (SightingRecorder), the
        // "reported alive" request could read a stale Alive=true, slip past
        // VerifyNotAlreadyDeadAsync's guard, and silently resurrect a gull the concurrent
        // "reported dead" request had just correctly marked dead. Whichever request's lock
        // section runs first, the death report can never be silently overwritten back to alive
        // afterwards — so the bird's final state must always converge on dead.
        await this.SeedBirdAsync(metalRing: "GJRACE01", colourRingCode: "F:J80", colourRingColour: "Orange");
        var client = this.CreateClient();

        var deadTask = client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J80", ringColour: "Orange", status: "Dead"));
        var aliveTask = client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J80", ringColour: "Orange", status: "Alive"));
        var responses = await Task.WhenAll(deadTask, aliveTask);

        // Reporting dead is never rejected by the resurrection guard, regardless of race order.
        responses[0].StatusCode.ShouldBe(HttpStatusCode.Created);
        // The alive report either won the race (ran before the death committed) or lost it
        // (ran after, and was correctly rejected) — both are valid outcomes of a fair race.
        responses[1].StatusCode.ShouldBeOneOf(HttpStatusCode.Created, (HttpStatusCode)422);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var bird = await dbContext.Birds.SingleAsync(b => b.MetalRing == "GJRACE01");
        bird.Alive.ShouldBeFalse();
    }

    [Fact]
    public async Task Concurrent_submissions_with_different_dates_converge_on_the_later_dated_status_not_lock_order()
    {
        // Reproduces the race the audit flagged: reading "what's currently the latest sighting"
        // outside the row lock let two near-simultaneous submissions both see the same stale
        // (empty) history and both decide isMostRecent=true independently — whichever happened
        // to acquire the lock *second* would then win unconditionally, even if its own sighting
        // date was actually the older of the two. The correct outcome must depend only on which
        // submission's date is later, never on HTTP/lock timing.
        //
        // The older report says Alive, the newer says Dead — chosen so the result is
        // unambiguous regardless of race order: VerifyNotAlreadyDeadAsync never vetoes a "Dead"
        // report, so the Dead (later-dated) submission always succeeds and always determines the
        // bird's final state if the fix is working. Under the old bug, if the older (Alive)
        // request happened to win the lock second, it would wrongly overwrite Alive=true after
        // Dead had already (correctly) set it to false.
        await this.SeedBirdAsync(metalRing: "GJRACE02", colourRingCode: "F:J90", colourRingColour: "Orange");
        var client = this.CreateClient();

        var olderAliveTask = client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J90", ringColour: "Orange", status: "Alive", date: "2024-01-01"));
        var newerDeadTask = client.PostAsync(
            "/sightings", BuildForm(colourRingCode: "F:J90", ringColour: "Orange", status: "Dead", date: "2024-06-01"));
        var responses = await Task.WhenAll(olderAliveTask, newerDeadTask);

        responses.ShouldAllBe(r => r.StatusCode == HttpStatusCode.Created);

        using var scope = this.Factory.Services.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<Infrastructure.Persistence.FlatHolmGullsDbContext>();
        var spotlogCount = await dbContext.Spotlogs.CountAsync(s => s.MetalRing == "GJRACE02");
        spotlogCount.ShouldBe(2);
        var bird = await dbContext.Birds.SingleAsync(b => b.MetalRing == "GJRACE02");
        bird.Alive.ShouldBeFalse();
    }

    private static readonly byte[] ValidJpegBytes =
        [0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01];

    private static ByteArrayContent JpegContent()
    {
        var content = new ByteArrayContent(ValidJpegBytes);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("image/jpeg");
        return content;
    }

    private async Task SeedBirdAsync(
        string metalRing,
        string colourRingCode,
        string colourRingColour,
        string specie = "Herring Gull",
        bool alive = true) =>
        await this.SeedAsync(db =>
        {
            db.Birds.Add(SeedData.Bird(metalRing, colourRingCode, colourRingColour, specie, alive));
            return Task.CompletedTask;
        });

    private static MultipartFormDataContent BuildForm(
        string colourRingCode,
        string ringColour,
        string status = "Alive",
        string species = "HerringGull",
        string? date = null,
        string? email = null,
        bool notifyOnFutureSightings = false)
    {
        var form = new MultipartFormDataContent
        {
            { new StringContent(colourRingCode), "ColourRingCode" },
            { new StringContent(ringColour), "RingColour" },
            { new StringContent(status), "Status" },
            { new StringContent(species), "Species" },
            { new StringContent(date ?? "2026-01-10"), "Date" },
            { new StringContent("51.38"), "Latitude" },
            { new StringContent("-3.13"), "Longitude" },
            { new StringContent(notifyOnFutureSightings.ToString()), "NotifyOnFutureSightings" },
        };

        if (email is not null)
        {
            form.Add(new StringContent(email), "Email");
        }

        return form;
    }
}
