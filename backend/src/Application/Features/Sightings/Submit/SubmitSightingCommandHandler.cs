namespace Application.Features.Sightings.Submit;

using Application.Abstractions;
using Application.Common.Email;
using Application.Common.Exceptions;
using Domain.Entities;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class SubmitSightingCommandHandler
    : IRequestHandler<SubmitSightingCommand, SubmitSightingResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IDateTimeProvider clock;
    private readonly IReverseGeocoder geocoder;
    private readonly IEmailQueue emailQueue;
    private readonly AppOptions appOptions;

    public SubmitSightingCommandHandler(
        IApplicationDbContext dbContext,
        IPhotoStorage photoStorage,
        IDateTimeProvider clock,
        IReverseGeocoder geocoder,
        IEmailQueue emailQueue,
        AppOptions appOptions)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.clock = clock;
        this.geocoder = geocoder;
        this.emailQueue = emailQueue;
        this.appOptions = appOptions;
    }

    public async Task<SubmitSightingResponse> Handle(SubmitSightingCommand request, CancellationToken cancellationToken)
    {
        var bird = await this.ResolveBirdAsync(request.ColourRingCode, request.RingColour, cancellationToken);
        var metalRing = bird.MetalRing;

        VerifySpecies(bird, request.Species);

        var isAlive = request.Status == SightingStatus.Alive;
        var sightingUtc = DateTime.SpecifyKind(request.Date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

        // bird.Alive always reflects the sighting with the latest Ts, not simply "the last one
        // submitted" — a backdated report (e.g. logging an old photo) must never override a
        // more recent sighting's status. A tie on Ts goes to the incoming submission: it is,
        // by definition, the freshest information we have for that date.
        var latestExisting = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing == metalRing)
            .OrderByDescending(s => s.Ts)
            .ThenByDescending(s => s.SubmissionTs)
            .FirstOrDefaultAsync(cancellationToken);
        var isMostRecent = latestExisting is null || sightingUtc >= latestExisting.Ts;

        // Runs in its own short transaction, immediately, in isolation from everything else in
        // this method — no photo storage or other external I/O inside this scope — so a second
        // near-simultaneous submission for the same bird can't race this decision: without the
        // lock, both requests could read a stale bird.Alive, both pass
        // VerifyNotAlreadyDeadAsync's check, and the second SaveChangesAsync would silently
        // overwrite the first's Alive value — in the worst case resurrecting a gull the first
        // request had just correctly marked dead. FOR UPDATE forces the second request to wait
        // for the first to commit and then see its up-to-date value instead. Deliberately its
        // own SaveChangesAsync rather than riding along with the spotlog insert below: EF's
        // retrying execution strategy (Infrastructure.DependencyInjection's
        // EnableRetryOnFailure) requires user-managed transactions to run inside
        // CreateExecutionStrategy(), whose retry contract assumes the wrapped work is safe to
        // replay from scratch — true here (no side effects outside the DB), not true once photo
        // storage I/O is involved.
        var wasAlive = bird.Alive;
        if (isMostRecent)
        {
            await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                await using var transaction = await this.dbContext.Database.BeginTransactionAsync(cancellationToken);
                await this.dbContext.LockBirdForUpdateAsync(metalRing, cancellationToken);
                wasAlive = bird.Alive;

                try
                {
                    await this.VerifyNotAlreadyDeadAsync(bird, isAlive, cancellationToken);
                }
                catch
                {
                    // VerifyNotAlreadyDeadAsync already saved its own rejection notification
                    // before throwing — commit that write (instead of letting the transaction's
                    // disposal roll it back) before propagating the rejection to the caller.
                    await transaction.CommitAsync(cancellationToken);
                    throw;
                }

                bird.Alive = isAlive;
                await this.dbContext.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
            });
        }

        var placeName = await this.geocoder.GetPlaceNameAsync(request.Latitude, request.Longitude, cancellationToken);

        // Upload every photo to storage before writing anything to the database. Photo storage
        // is the least reliable step here (disk/network I/O); if it fails partway through with
        // the spotlog already committed, the client sees a 500 for a sighting that half-exists,
        // and a natural retry then creates a duplicate spotlog. Failing before any DB write
        // means a retry after a storage failure starts clean.
        var storedPhotoNames = new List<string>(request.Photos.Count);
        foreach (var upload in request.Photos)
        {
            var storedName = await this.photoStorage.SaveAsync(
                new PhotoContent(upload.FileName, upload.ContentType, upload.Content),
                cancellationToken);
            storedPhotoNames.Add(storedName);
        }

        var spotlog = new Spotlog
        {
            Ts = sightingUtc,
            SubmissionTs = this.clock.UtcNow,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            IsAlive = isAlive,
            MetalRing = metalRing,
            PlaceName = placeName,
            Email = request.Email,
            Notes = request.Notes,
        };

        this.dbContext.Spotlogs.Add(spotlog);

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Photos were already written to durable storage above. If the spotlog itself
            // never makes it into the database, leaving those files behind means every retry
            // (and there will be a retry — the client just saw a 500) writes more orphans that
            // nothing ever references or cleans up.
            await this.DeleteStoredPhotosAsync(storedPhotoNames, cancellationToken);
            throw;
        }

        // Deliberately after the spotlog is safely committed, in its own isolated save: this is
        // the only write in the whole request that can race a concurrent submission for the same
        // email against the unique index, and losing that race must never cost the caller their
        // sighting (mirrors SubscribeToRingAsync below).
        await this.PairEmailWithNameAsync(request.Email, request.ObserverName, cancellationToken);

        // Only the alive -> dead transition is newsworthy; re-reporting a known dead gull, or a
        // backdated report that doesn't move the bird's current status, is not. SpotId is only
        // known once the spotlog is saved.
        var becameDead = isMostRecent && wasAlive && !isAlive;
        if (becameDead)
        {
            this.dbContext.Notifications.Add(new Notification
            {
                Type = NotificationType.BirdReportedDead,
                MetalRing = metalRing,
                Ring = DisplayRing(bird),
                SpotId = spotlog.SpotId,
                CreatedTs = this.clock.UtcNow,
            });

            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        if (storedPhotoNames.Count > 0)
        {
            foreach (var storedName in storedPhotoNames)
            {
                this.dbContext.Photos.Add(new Photo
                {
                    PhotoName = storedName,
                    MetalRing = metalRing,
                    SpotId = spotlog.SpotId,
                });
            }

            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        await this.NotifySubscribersAsync(bird, request.Email, cancellationToken);
        await this.NotifyAdminRecipientsAsync(bird, spotlog, request, storedPhotoNames.Count, becameDead, cancellationToken);

        // Deliberately last: this is the only write in the whole request that can race a
        // concurrent submission for the same ring/email pair against a unique index. Isolating
        // it in its own SaveChangesAsync — after the sighting and its photos are already safely
        // committed — means losing this race never costs the caller their sighting.
        //
        // Gated on an explicit opt-in checkbox: the email/name above are always saved so an
        // admin can follow up manually, but only a submitter who asked to be notified gets
        // enrolled to receive future sighting emails for this ring.
        if (request.NotifyOnFutureSightings)
        {
            await this.SubscribeToRingAsync(metalRing, request.Email, cancellationToken);
        }

        return new(spotlog.SpotId, metalRing, storedPhotoNames);
    }

    private async Task DeleteStoredPhotosAsync(IReadOnlyList<string> storedPhotoNames, CancellationToken cancellationToken)
    {
        foreach (var name in storedPhotoNames)
        {
            await this.photoStorage.DeleteAsync(name, cancellationToken);
        }
    }

    private async Task SubscribeToRingAsync(string metalRing, string? email, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var alreadySubscribed = await this.dbContext.RingSubscribers.AsNoTracking()
            .AnyAsync(r => r.MetalRing == metalRing && r.Email == email, cancellationToken);

        if (alreadySubscribed)
        {
            return;
        }

        this.dbContext.RingSubscribers.Add(new RingSubscriber
        {
            MetalRing = metalRing,
            Email = email,
            IsActive = true,
            CreatedTs = this.clock.UtcNow,
        });

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent submission subscribed this email to this ring first, tripping the
            // unique (MetalRing, Email) index. The subscription exists either way, so this is
            // not an error — just don't let a race over a "nice to have" subscription fail a
            // sighting that has already been safely recorded.
            this.DetachAddedEntries();
        }

        await this.EnsurePreferenceTokenAsync(email, cancellationToken);
    }

    // Every subscribed address needs an opaque token so a future notification email can link to
    // a "manage your preferences" page without ever putting the address itself in a URL (browser
    // history, Referer headers, server logs). Runs after the subscription commit above, in its
    // own isolated save for the same reason as the rest of this file: losing a race on this
    // "nice to have" token must never fail a sighting that already saved successfully.
    private async Task EnsurePreferenceTokenAsync(string email, CancellationToken cancellationToken)
    {
        var alreadyHasToken = await this.dbContext.EmailPreferenceTokens.AsNoTracking()
            .AnyAsync(t => t.Email == email, cancellationToken);

        if (alreadyHasToken)
        {
            return;
        }

        this.dbContext.EmailPreferenceTokens.Add(new EmailPreferenceToken
        {
            Email = email,
            Token = Guid.NewGuid().ToString("N"),
            CreatedTs = this.clock.UtcNow,
        });

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent submission created this email's token first, tripping the unique
            // index. The token exists either way.
            this.DetachAddedEntries();
        }
    }

    // After a caught DbUpdateException, EF Core leaves the failed entities Added in the change
    // tracker. This DbContext is request-scoped, so AuditBehaviour re-uses it after the handler
    // returns to write the audit log entry — its own SaveChangesAsync would otherwise re-attempt
    // (and re-fail on) the same poisoned insert, silently losing the audit trail for exactly the
    // requests that hit a race.
    private void DetachAddedEntries()
    {
        foreach (var entry in this.dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }

    private async Task NotifySubscribersAsync(BirdBto bird, string? submitterEmail, CancellationToken cancellationToken)
    {
        // The == / != below run as SQL under the table's case-insensitive (_ci) collation, so
        // this is effectively the same OrdinalIgnoreCase comparison the rest of this file uses —
        // just translatable, unlike string.Equals(..., StringComparison), which EF Core's MySQL
        // provider cannot turn into SQL and throws at query time.
        var recipients = await this.dbContext.RingSubscribers.AsNoTracking()
            .Where(r => r.MetalRing == bird.MetalRing && r.IsActive && r.Email != submitterEmail)
            .Select(r => r.Email)
            .Distinct()
            .ToListAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            return;
        }

        // Fetched once for every recipient rather than per-recipient — SubscribeToRingAsync
        // guarantees every subscriber has a token, but a legacy subscriber row predating the
        // unsubscribe feature (before the 0016 migration's backfill ran) might not.
        var tokensByEmail = await this.dbContext.EmailPreferenceTokens.AsNoTracking()
            .Where(t => recipients.Contains(t.Email))
            .ToDictionaryAsync(t => t.Email, t => t.Token, StringComparer.OrdinalIgnoreCase, cancellationToken);

        var ring = DisplayRing(bird);
        var subject = $"New sighting logged for gull {ring}";

        foreach (var email in recipients)
        {
            var token = tokensByEmail.GetValueOrDefault(email);
            var html = BuildSubscriberNotificationHtml(bird, ring, this.appOptions.PublicUrl, token);
            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }

    private static string BuildSubscriberNotificationHtml(
        BirdBto bird, string ring, string publicUrl, string? unsubscribeToken)
    {
        // Ring/colour values originate from admin CSV/XLSX import with only a length check
        // (ColourRingParser.cs), not a character restriction, so this must be encoded.
        var encodedRing = System.Net.WebUtility.HtmlEncode(ring);
        var trimmedPublicUrl = publicUrl.TrimEnd('/');
        var body =
            $"<p>Hello,</p><p>A new sighting has just been reported for the gull <strong>{encodedRing}</strong> " +
            "that you asked to follow on the Flat Holm Gulls scheme.</p>" +
            EmailTemplate.Button("View this gull", BuildBirdLink(bird, trimmedPublicUrl)) +
            "<p>Thank you for contributing to our seabird ringing project.</p>";

        if (unsubscribeToken is not null)
        {
            body += EmailTemplate.SecondaryLink(
                "Manage which gulls you get emailed about",
                $"{trimmedPublicUrl}/unsubscribe/{Uri.EscapeDataString(unsubscribeToken)}");
        }

        return EmailTemplate.Wrap($"New sighting logged for gull {ring}", body);
    }

    private async Task NotifyAdminRecipientsAsync(
        BirdBto bird,
        Spotlog spotlog,
        SubmitSightingCommand request,
        int photoCount,
        bool becameDead,
        CancellationToken cancellationToken)
    {
        var recipients = await this.dbContext.AdminNotificationRecipients.AsNoTracking()
            .Where(r => r.IsActive)
            .Select(r => r.Email)
            .ToListAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            return;
        }

        var ring = DisplayRing(bird);
        var subject = becameDead
            ? $"Gull {ring} reported DEAD — new sighting logged"
            : $"New sighting logged for gull {ring}";
        var html = BuildAdminNotificationHtml(bird, spotlog, request, ring, photoCount, becameDead);

        foreach (var email in recipients)
        {
            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }

    private static string BuildAdminNotificationHtml(
        BirdBto bird, Spotlog spotlog, SubmitSightingCommand request, string ring, int photoCount, bool becameDead)
    {
        var rows = new List<(string Label, string Value)>
        {
            ("Ring", ring),
            ("Metal ring", bird.MetalRing),
        };

        if (!string.IsNullOrWhiteSpace(bird.Specie))
        {
            rows.Add(("Species", bird.Specie));
        }

        rows.Add(("Sighting date", spotlog.Ts.ToBritishDate()));

        if (!string.IsNullOrWhiteSpace(spotlog.PlaceName))
        {
            rows.Add(("Place", spotlog.PlaceName));
        }

        rows.Add((
            "Coordinates",
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{spotlog.Latitude}, {spotlog.Longitude}")));

        if (!string.IsNullOrWhiteSpace(request.ObserverName))
        {
            rows.Add(("Observer name", request.ObserverName));
        }

        if (!string.IsNullOrWhiteSpace(request.Email))
        {
            rows.Add(("Observer email", request.Email));
        }

        if (!string.IsNullOrWhiteSpace(spotlog.Notes))
        {
            rows.Add(("Notes", spotlog.Notes));
        }

        rows.Add(("Photos submitted", photoCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        var statusBadge = EmailTemplate.Badge(spotlog.IsAlive ? "Alive" : "Dead", danger: !spotlog.IsAlive);
        var deathBanner = becameDead
            ? "<p style=\"margin:0 0 14px;font-weight:600;color:#d8452a;\">This gull has just been marked as dead.</p>"
            : string.Empty;

        var body =
            $"<p>Hello,</p>{deathBanner}" +
            $"<p>A new sighting has just been logged on the Flat Holm Gulls scheme. {statusBadge}</p>" +
            EmailTemplate.DetailTable(rows);

        return EmailTemplate.Wrap($"New sighting logged for gull {ring}", body);
    }

    private async Task PairEmailWithNameAsync(string? email, string? name, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var alreadyPaired = await this.dbContext.EmailContacts
            .AnyAsync(e => e.Address == email, cancellationToken);

        if (alreadyPaired)
        {
            return;
        }

        this.dbContext.EmailContacts.Add(new EmailContact
        {
            Address = email,
            Name = name,
        });

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // A concurrent submission paired this email first, tripping the unique index. The
            // pairing exists either way — this isn't an error, just don't fail a sighting that
            // has already been safely recorded over a race on a "nice to have" name pairing.
            this.DetachAddedEntries();
        }
    }

    /// <summary>
    /// Death is final: once a gull's current status is dead, it cannot be reported alive again
    /// by a sighting that would become the new current status (the caller only invokes this
    /// when the incoming sighting is the most recent one). A backdated sighting that predates
    /// the death is not a resurrection attempt — it never reaches this check. A reused colour
    /// ring resolves to a newer <see cref="BirdBto"/> row, so this only blocks resurrecting the
    /// same bird. The attempt is worth telling the admin about, so it is saved before the
    /// request is rejected — at this point the change tracker holds only the untouched bird,
    /// so this persists the notification and nothing else.
    /// </summary>
    private async Task VerifyNotAlreadyDeadAsync(BirdBto bird, bool isAlive, CancellationToken cancellationToken)
    {
        if (!isAlive || bird.Alive)
        {
            return;
        }

        this.dbContext.Notifications.Add(new Notification
        {
            Type = NotificationType.DeadBirdReportedAlive,
            MetalRing = bird.MetalRing,
            Ring = DisplayRing(bird),
            CreatedTs = this.clock.UtcNow,
        });

        await this.dbContext.SaveChangesAsync(cancellationToken);

        throw new SightingRuleException(
            ErrorCodes.BirdMarkedDead,
            "This gull was marked as dead and cannot be reported as alive.");
    }

    /// <summary>The colour ring if the bird has one, otherwise the metal ring.</summary>
    private static string DisplayRing(BirdBto bird)
    {
        var ring = string.Join(" ", new[] { bird.ColourRingColour, bird.ColourRingCode }
            .Where(part => !string.IsNullOrWhiteSpace(part)));

        return string.IsNullOrWhiteSpace(ring) ? bird.MetalRing : ring;
    }

    /// <summary>
    /// Builds a link to the bird's public record page. Uses the colour ring code (with the
    /// colour as a disambiguating query param, matching how the frontend resolves a reused
    /// colour ring — see LookupBirdQueryHandler) rather than DisplayRing's combined
    /// "colour code" label, which isn't a valid search value on its own. Falls back to the
    /// metal ring when the bird has no colour ring code.
    /// </summary>
    private static string BuildBirdLink(BirdBto bird, string trimmedPublicUrl)
    {
        if (string.IsNullOrWhiteSpace(bird.ColourRingCode))
        {
            return $"{trimmedPublicUrl}/bird/{Uri.EscapeDataString(bird.MetalRing)}";
        }

        var link = $"{trimmedPublicUrl}/bird/{Uri.EscapeDataString(bird.ColourRingCode)}";
        return string.IsNullOrWhiteSpace(bird.ColourRingColour)
            ? link
            : $"{link}?colour={Uri.EscapeDataString(bird.ColourRingColour)}";
    }

    private static void VerifySpecies(BirdBto bird, GullSpecies selected)
    {
        if (string.IsNullOrWhiteSpace(bird.Specie))
        {
            return;
        }

        if (Normalize(bird.Specie) == Normalize(selected.ToString()))
        {
            return;
        }

        throw new SightingRuleException(ErrorCodes.SpeciesMismatch, "The specie is not correct");
    }

    private static string Normalize(string value) =>
        new(value.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    private async Task<BirdBto> ResolveBirdAsync(string colourRingCode, string ringColour, CancellationToken cancellationToken)
    {
        var (withPrefix, withoutPrefix) = ColourRingCode.Variants(colourRingCode);

        var bird = await this.dbContext.Birds
            .Where(b => (b.ColourRingCode == withPrefix || b.ColourRingCode == withoutPrefix) && b.ColourRingColour == ringColour)
            // A reused colour ring can have two birds tied on Ts (both unringed/legacy zero
            // dates, or genuinely the same date) — without a secondary sort, MySQL gives no
            // ordering guarantee among tied rows, so the same query could non-deterministically
            // resolve to a different bird across executions. MetalRing as a tiebreaker makes
            // this deterministic; which bird wins the tie doesn't matter, only that it's stable.
            .OrderByDescending(b => b.Ts)
            .ThenByDescending(b => b.MetalRing)
            .FirstOrDefaultAsync(cancellationToken);

        if (bird is null)
        {
            throw new SightingRuleException(
                ErrorCodes.ColourRingNotFound,
                "The colour ring code does not exist.");
        }

        return bird;
    }
}
