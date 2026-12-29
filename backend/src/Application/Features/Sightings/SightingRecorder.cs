namespace Application.Features.Sightings;

using Application.Abstractions;
using Application.Common.Email;
using Application.Common.Exceptions;
using Application.Features.Sightings.Submit;
using Domain.Entities;
using Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.Errors;
using Shared.Formatting;

/// <summary>
/// Records one sighting and runs its follow-up work. Shared by the single and the batch
/// submission, so both apply the same rules.
/// </summary>
public sealed class SightingRecorder
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IDateTimeProvider clock;
    private readonly IEmailQueue emailQueue;
    private readonly AppOptions appOptions;
    private readonly ILogger<SightingRecorder> logger;

    public SightingRecorder(
        IApplicationDbContext dbContext,
        IPhotoStorage photoStorage,
        IDateTimeProvider clock,
        IEmailQueue emailQueue,
        AppOptions appOptions,
        ILogger<SightingRecorder> logger)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.clock = clock;
        this.emailQueue = emailQueue;
        this.appOptions = appOptions;
        this.logger = logger;
    }

    /// <param name="request">The sighting to record, already validated.</param>
    /// <param name="resolvePlaceName">
    /// Called only when a new sighting is about to be saved, so a replayed submission never pays
    /// for a geocoding lookup.
    /// </param>
    /// <param name="adminDigest">
    /// When given, no admin email is sent for this sighting; a newly saved sighting is added here
    /// instead so the caller can send one summary. A replayed submission adds nothing.
    /// </param>
    /// <param name="cancellationToken">Cancels the work that precedes the commit.</param>
    public async Task<SubmitSightingResponse> RecordAsync(
        SubmitSightingCommand request,
        Func<CancellationToken, Task<string?>> resolvePlaceName,
        ICollection<SavedSighting>? adminDigest,
        CancellationToken cancellationToken)
    {
        // A retry of a submission that already succeeded (the client never saw the response) gets
        // the original result back: no second sighting, no photos stored again, no emails re-sent.
        // That only holds if it carries the same details; a reused key with different details is
        // rejected.
        if (request.SubmissionId is not null)
        {
            var existing = await this.FindExistingSubmissionAsync(request, cancellationToken);
            if (existing is not null)
            {
                return existing;
            }

            await this.RejectIfDeletedAsync(request.SubmissionId.Value, cancellationToken);
        }

        var bird = await this.ResolveBirdAsync(request.ColourRingCode, request.RingColour, cancellationToken);
        var metalRing = bird.MetalRing;

        VerifySpecies(bird, request.Species);

        var isAlive = request.Status == SightingStatus.Alive;
        var sightingUtc = ToSightingUtc(request.Date);
        var placeName = await resolvePlaceName(cancellationToken);

        // Upload every photo to storage before writing anything to the database. Photo storage
        // is the least reliable step here (disk/network I/O); if it fails partway through with
        // the spotlog already committed, the client sees a 500 for a sighting that half-exists,
        // and a natural retry then creates a duplicate spotlog. Failing before any DB write
        // means a retry after a storage failure starts clean. This now also means a rejected
        // "already dead" submission (below) has already paid this I/O cost and needs cleanup —
        // a small waste on a rare path, accepted so the spotlog insert itself can move inside
        // the lock below (see next comment for why that's necessary).
        var storedPhotoNames = new List<string>(request.Photos.Count);
        foreach (var upload in request.Photos)
        {
            var storedName = await this.photoStorage.SaveAsync(
                new PhotoContent(upload.FileName, upload.ContentType, upload.Content),
                cancellationToken);
            storedPhotoNames.Add(storedName);
        }

        // bird.Alive always reflects the sighting with the latest Ts, not simply "the last one
        // submitted" — a backdated report (e.g. logging an old photo) must never override a
        // more recent sighting's status. A tie on Ts goes to the incoming submission: it is,
        // by definition, the freshest information we have for that date.
        //
        // Both the "what's currently the latest sighting" read AND the spotlog insert itself
        // happen inside this single locked transaction — not just the Alive write. Reading
        // latestExisting outside the lock (the previous approach) let two near-simultaneous
        // submissions for the same bird both see the same stale "latest sighting so far" and
        // both independently decide isMostRecent=true; whichever acquired the lock *second*
        // then won regardless of whose sighting date was actually more recent, silently
        // overwriting the first's correct Alive value. Serializing on the bird's row lock only
        // closes that gap if the rival's spotlog is actually visible in this fresh read — which
        // requires the rival's insert to also have happened inside its own lock, before it
        // released. FOR UPDATE forces this request to wait for a concurrent one to fully commit
        // (spotlog row included) before its own read runs.
        //
        // Constructing the Spotlog entity fresh on every attempt (rather than reusing one
        // captured from outside), combined with detaching any leftover Added entities from a
        // failed attempt (see inside the delegate below), matters because EF's retrying
        // execution strategy (Infrastructure.DependencyInjection's EnableRetryOnFailure) re-runs
        // this whole delegate from scratch on a transient failure. Geocoding and photo storage
        // stay outside (external I/O, not safe to retry blindly), which is exactly why they're
        // resolved above, before this block.
        var fingerprint = request.SubmissionId is null ? null : SubmissionFingerprint.Compute(request);
        var wasAlive = bird.Alive;
        var isMostRecent = false;
        var becameDead = false;
        Spotlog? spotlog = null;
        try
        {
            await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
            {
                // EnableRetryOnFailure re-runs this whole delegate from scratch on a transient
                // failure, but the change tracker is NOT reset between attempts: if a previous
                // attempt got as far as Spotlogs.Add(...)/Photos.Add(...) before the transient
                // failure hit, those entities are still sitting in the tracker as Added. Without
                // this, the next attempt would add a second, distinct Spotlog/Photo/Notification
                // instance alongside them and SaveChangesAsync would insert both — a duplicated
                // sighting from a single request. Clearing Added state first guarantees every
                // attempt starts from a clean slate.
                this.DetachAddedEntries();

                await using var transaction = await this.dbContext.Database.BeginTransactionAsync(cancellationToken);

                // LockBirdForUpdateAsync merges the freshly locked row's values onto the tracked
                // `bird` instance, so wasAlive below is read only after that merge — otherwise it
                // would silently read the pre-lock, possibly stale, Alive value.
                await this.dbContext.LockBirdForUpdateAsync(metalRing, cancellationToken);
                wasAlive = bird.Alive;

                // Checked again here: an admin may have deleted this submission's sighting while
                // the geocoding and photo uploads above were still running. This only fully excludes
                // a concurrent delete when the delete locks this same bird row; see
                // DeleteSpotlogCommandHandler for the residual race when the spotlog's ring and this
                // request's colour ring resolve to different birds.
                if (request.SubmissionId is { } key)
                {
                    await this.RejectIfDeletedAsync(key, cancellationToken);
                }

                var latestExisting = await this.dbContext.Spotlogs.AsNoTracking()
                    .Where(s => s.MetalRing == metalRing)
                    .OrderByDescending(s => s.Ts)
                    .ThenByDescending(s => s.SubmissionTs)
                    .FirstOrDefaultAsync(cancellationToken);
                isMostRecent = latestExisting is null || sightingUtc >= latestExisting.Ts;

                if (isMostRecent)
                {
                    try
                    {
                        await this.VerifyNotAlreadyDeadAsync(bird, isAlive, cancellationToken);
                    }
                    catch
                    {
                        // VerifyNotAlreadyDeadAsync already saved its own rejection notification
                        // before throwing — commit that write (instead of letting the
                        // transaction's disposal roll it back) before propagating the rejection.
                        await transaction.CommitAsync(cancellationToken);
                        throw;
                    }
                }

                spotlog = new Spotlog
                {
                    Ts = sightingUtc,
                    SubmissionTs = this.clock.UtcNow,
                    Latitude = request.Latitude,
                    Longitude = request.Longitude,
                    IsAlive = isAlive,
                    MetalRing = metalRing,
                    PlaceName = placeName,
                    Email = request.Email,
                    UserId = request.UserId,
                    Notes = request.Notes,
                    SubmissionId = request.SubmissionId,
                    SubmissionFingerprint = fingerprint,
                };
                this.dbContext.Spotlogs.Add(spotlog);

                // An admin's manually-set Alive value (BirdBto.AliveManualOverride) always wins
                // over what any spotlog implies — including this one, even though it's the most
                // recent — the same rule SpotlogAliveReconciler enforces for every admin-side
                // write path. Without this, a public submission could silently overturn a
                // deliberate admin correction (e.g. marking a bird known dead when no spotlog yet
                // reflects it) the moment a new sighting came in.
                var updatesAlive = isMostRecent && !bird.AliveManualOverride;
                if (updatesAlive)
                {
                    bird.Alive = isAlive;
                }

                // Flushed now (rather than after the transaction commits) so spotlog.SpotId is
                // populated in time for the Notification/Photo rows below, and so a failure
                // writing either of them rolls back the whole sighting instead of leaving the
                // client with a 500 for a sighting that's actually already durably saved (which
                // a natural retry would then duplicate) and photos orphaned on disk.
                await this.dbContext.SaveChangesAsync(cancellationToken);

                // Only the alive -> dead transition is newsworthy; re-reporting a known dead
                // gull, a backdated report that doesn't move the bird's current status, or one an
                // admin override held back from actually applying, is not.
                becameDead = updatesAlive && wasAlive && !isAlive;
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
                }

                foreach (var storedName in storedPhotoNames)
                {
                    this.dbContext.Photos.Add(new Photo
                    {
                        PhotoName = storedName,
                        MetalRing = metalRing,
                        SpotId = spotlog.SpotId,
                    });
                }

                if (becameDead || storedPhotoNames.Count > 0)
                {
                    await this.dbContext.SaveChangesAsync(cancellationToken);
                }

                await transaction.CommitAsync(cancellationToken);
            });
        }
        catch (DbUpdateException) when (request.SubmissionId is not null)
        {
            // Two requests carrying the same key arrived at once and both passed the check at the
            // top; the unique index let only one of them in. This one's photos are surplus, and
            // the caller should get the sighting the winner recorded rather than an error.
            await this.DeleteStoredPhotosAsync(storedPhotoNames, cancellationToken);
            this.DetachAddedEntries();

            var existing = await this.FindExistingSubmissionAsync(request, cancellationToken);
            if (existing is not null)
            {
                return existing;
            }

            // The winner's sighting was deleted by an administrator before this lookup ran (the
            // delete either waited for the bird lock this request held or took a different bird's
            // lock, so it can commit right after the rollback).
            await this.RejectIfDeletedAsync(request.SubmissionId.Value, cancellationToken);

            throw;
        }
        catch
        {
            await this.DeleteStoredPhotosAsync(storedPhotoNames, cancellationToken);
            throw;
        }

        // The try block above only completes without throwing once the delegate has run to
        // completion, at which point spotlog is always assigned.
        var savedSpotlog = spotlog!;

        // Added as soon as the sighting is committed, so it is reported even if later follow-up
        // work fails.
        adminDigest?.Add(new SavedSighting(bird, savedSpotlog, storedPhotoNames.Count, becameDead));

        // The sighting is committed. From here on, a client hanging up must not cancel its
        // follow-up work: a retry with the same key takes the replay path above and never reaches
        // these steps again, so anything cancelled here would be lost for good. Same reasoning as
        // AuditBehaviour.
        var afterCommit = CancellationToken.None;

        // Deliberately after the spotlog is safely committed, in its own isolated save: this is
        // the only write in the whole request that can race a concurrent submission for the same
        // email against the unique index, and losing that race must never cost the caller their
        // sighting (mirrors SubscribeToRingAsync below).
        await this.PairEmailWithNameAsync(
            request.Email, request.ObserverName, fromAccount: request.UserId is not null, afterCommit);

        await this.NotifySubscribersAsync(bird, request.Email, afterCommit);
        if (adminDigest is null)
        {
            await this.NotifyAdminRecipientsAsync(bird, savedSpotlog, request, storedPhotoNames.Count, becameDead, afterCommit);
        }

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
            await this.SubscribeToRingAsync(
                metalRing, request.Email, reactivate: request.UserId is not null, afterCommit);
        }

        return new(savedSpotlog.SpotId, bird.PublicId, storedPhotoNames);
    }

    /// <summary>
    /// Sends each active admin recipient one email covering every sighting a batch saved.
    /// </summary>
    public async Task NotifyAdminRecipientsOfBatchAsync(
        IReadOnlyList<SavedSighting> saved,
        string? observerName,
        string? observerEmail,
        CancellationToken cancellationToken)
    {
        if (saved.Count == 0)
        {
            return;
        }

        var recipients = await this.dbContext.AdminNotificationRecipients.AsNoTracking()
            .Where(r => r.IsActive)
            .Select(r => r.Email)
            .ToListAsync(cancellationToken);

        if (recipients.Count == 0)
        {
            return;
        }

        var count = saved.Count;
        var dead = saved.Where(s => s.BecameDead).ToList();
        var logged = count == 1 ? "New sighting logged for 1 gull" : $"New sightings logged for {count} gulls";
        var subject = dead.Count switch
        {
            0 => logged,
            1 => $"Gull {DisplayRing(dead[0].Bird)} reported DEAD — {logged}",
            _ => $"{dead.Count} gulls reported DEAD — {logged}",
        };
        var html = BuildAdminDigestHtml(saved, observerName, observerEmail, subject);

        foreach (var email in recipients)
        {
            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }

    private async Task<SubmitSightingResponse?> FindExistingSubmissionAsync(SubmitSightingCommand request, CancellationToken cancellationToken)
    {
        var submissionId = request.SubmissionId!.Value;
        var spotlog = await this.dbContext.Spotlogs.AsNoTracking()
            .FirstOrDefaultAsync(s => s.SubmissionId == submissionId, cancellationToken);

        if (spotlog is null)
        {
            return null;
        }

        // The request is compared with the fingerprint stored at insert, never with the current
        // rows: admins may since have edited the spotlog, its photos or the bird's ring. A row
        // without a fingerprint, or with a version this build does not know, has nothing to compare
        // against.
        if (SubmissionFingerprint.Contradicts(spotlog.SubmissionFingerprint, request))
        {
            throw new SightingRuleException(
                ErrorCodes.IdempotencyKeyReused,
                "This gull was already saved with different details.");
        }

        var publicId = await this.dbContext.Birds.AsNoTracking()
            .Where(b => b.MetalRing == spotlog.MetalRing)
            .Select(b => b.PublicId)
            .FirstOrDefaultAsync(cancellationToken);

        var photoNames = await this.dbContext.Photos.AsNoTracking()
            .Where(p => p.SpotId == spotlog.SpotId)
            .OrderBy(p => p.Id)
            .Select(p => p.PhotoName)
            .ToListAsync(cancellationToken);

        return new(spotlog.SpotId, publicId ?? string.Empty, photoNames);
    }

    private async Task RejectIfDeletedAsync(Guid submissionId, CancellationToken cancellationToken)
    {
        var wasDeleted = await this.dbContext.DeletedSubmissions.AsNoTracking()
            .AnyAsync(d => d.SubmissionId == submissionId, cancellationToken);

        if (wasDeleted)
        {
            throw new SightingRuleException(
                ErrorCodes.SubmissionDeleted,
                "This sighting was removed by an administrator.");
        }
    }

    private static DateTime ToSightingUtc(DateOnly date) =>
        DateTime.SpecifyKind(date.ToDateTime(TimeOnly.MinValue), DateTimeKind.Utc);

    private async Task DeleteStoredPhotosAsync(IReadOnlyList<string> storedPhotoNames, CancellationToken cancellationToken)
    {
        // Cleanup of files this failed submission wrote. They have no Photo row and their names
        // were never returned to anyone, so a file that cannot be removed is only disk waste:
        // log it and carry on, so the real outcome (the winner's sighting, or the original
        // error about to be rethrown) is not replaced by a cleanup failure.
        foreach (var name in storedPhotoNames)
        {
            try
            {
                await this.photoStorage.DeleteAsync(name, cancellationToken);
            }
            catch (IOException ex)
            {
                this.logger.LogWarning(ex, "Could not delete orphaned photo {PhotoName} after a failed submission", name);
            }
        }
    }

    private async Task SubscribeToRingAsync(
        string metalRing, string? email, bool reactivate, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return;
        }

        var subscription = await this.dbContext.RingSubscribers
            .FirstOrDefaultAsync(r => r.MetalRing == metalRing && r.Email == email, cancellationToken);

        if (subscription is not null)
        {
            // Only a proven owner of the address may undo an unsubscribe.
            if (reactivate && !subscription.IsActive)
            {
                subscription.IsActive = true;
                await this.dbContext.SaveChangesAsync(cancellationToken);
            }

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

    // Every subscribed address needs an opaque token so a notification email can link to a
    // "manage your preferences" page without ever putting the address itself in a URL (browser
    // history, Referer headers, server logs). The token is created on subscribing and repaired on
    // send. It is saved on its own, after the sighting commit, for the same reason as the rest of
    // this file: failing to save a token must never fail a sighting that already saved
    // successfully. Returns null when no token can be obtained.
    private async Task<string?> EnsurePreferenceTokenAsync(string email, CancellationToken cancellationToken)
    {
        var existingToken = this.dbContext.EmailPreferenceTokens.AsNoTracking()
            .Where(t => t.Email == email)
            .Select(t => t.Token);

        var token = await existingToken.FirstOrDefaultAsync(cancellationToken);
        if (token is not null)
        {
            return token;
        }

        var entity = new EmailPreferenceToken
        {
            Email = email,
            Token = Guid.NewGuid().ToString("N"),
            CreatedTs = this.clock.UtcNow,
        };
        this.dbContext.EmailPreferenceTokens.Add(entity);

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
            return entity.Token;
        }
        catch (DbUpdateException)
        {
            // A concurrent submission may have created this email's token first, tripping the
            // unique index. If so, use that one.
            this.DetachAddedEntries();
            return await existingToken.FirstOrDefaultAsync(cancellationToken);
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

        // Usually fetched in one query; any subscriber still without a token (a failed save after
        // subscribing, or a legacy row) gets one below.
        var tokensByEmail = await this.dbContext.EmailPreferenceTokens.AsNoTracking()
            .Where(t => recipients.Contains(t.Email))
            .ToDictionaryAsync(t => t.Email, t => t.Token, StringComparer.OrdinalIgnoreCase, cancellationToken);

        // Unlike DisplayRing(bird) (used for the admin-only notification below, and safe there),
        // this is sent to public subscribers — a bird with no colour ring must never have its
        // full metal ring appear in that email, in the subject line or the body. DisplayRingPublic
        // falls back to the bird's PublicId, never a masked-but-still-mostly-visible metal ring.
        var ring = DisplayRingPublic(bird);
        var subject = $"New sighting logged for gull {ring}";

        foreach (var email in recipients)
        {
            var token = tokensByEmail.GetValueOrDefault(email)
                ?? await this.EnsurePreferenceTokenAsync(email, cancellationToken);

            // Never send a subscriber email without its unsubscribe link; the next notification retries.
            if (token is null)
            {
                continue;
            }

            var html = BuildSubscriberNotificationHtml(bird, ring, this.appOptions.PublicUrl, token);
            await this.emailQueue.EnqueueAsync(new EmailMessage(email, subject, html), cancellationToken);
        }
    }

    private static string BuildSubscriberNotificationHtml(
        BirdBto bird, string ring, string publicUrl, string unsubscribeToken)
    {
        // Ring/colour values originate from admin CSV/XLSX import with only a length check
        // (ColourRingParser.cs), not a character restriction, so this must be encoded.
        var encodedRing = System.Net.WebUtility.HtmlEncode(ring);
        var trimmedPublicUrl = publicUrl.TrimEnd('/');
        var body =
            $"<p>Hello,</p><p>A new sighting has just been reported for the gull <strong>{encodedRing}</strong> " +
            "that you asked to follow on the Flat Holm Gulls scheme.</p>" +
            EmailTemplate.Button("View this gull", BuildBirdLink(bird, trimmedPublicUrl)) +
            "<p>Thank you for contributing to our seabird ringing project.</p>" +
            EmailTemplate.SecondaryLink(
                "Manage which gulls you get emailed about",
                $"{trimmedPublicUrl}/unsubscribe/{Uri.EscapeDataString(unsubscribeToken)}");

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

    private static string BuildAdminDigestHtml(
        IReadOnlyList<SavedSighting> saved, string? observerName, string? observerEmail, string subject)
    {
        // The date, place and coordinates are shared by the whole batch.
        var first = saved[0].Spotlog;

        var deadRings = saved
            .Where(s => s.BecameDead)
            .Select(s => System.Net.WebUtility.HtmlEncode(DisplayRing(s.Bird)))
            .ToList();
        var deathBanner = string.Empty;
        if (deadRings.Count > 0)
        {
            var announcement = deadRings.Count == 1
                ? $"Gull {deadRings[0]} has just been marked as dead."
                : $"{deadRings.Count} gulls have just been marked as dead: {string.Join(", ", deadRings)}.";
            deathBanner = $"<p style=\"margin:0 0 14px;font-weight:600;color:#d8452a;\">{announcement}</p>";
        }

        var intro = saved.Count == 1
            ? "A sighting of 1 gull has just been logged on the Flat Holm Gulls scheme."
            : $"Sightings of {saved.Count} gulls have just been logged together on the Flat Holm Gulls scheme.";

        var sharedRows = new List<(string Label, string Value)>
        {
            ("Sighting date", first.Ts.ToBritishDate()),
        };

        if (!string.IsNullOrWhiteSpace(first.PlaceName))
        {
            sharedRows.Add(("Place", first.PlaceName));
        }

        sharedRows.Add((
            "Coordinates",
            string.Create(
                System.Globalization.CultureInfo.InvariantCulture,
                $"{first.Latitude}, {first.Longitude}")));

        if (!string.IsNullOrWhiteSpace(observerName))
        {
            sharedRows.Add(("Observer name", observerName));
        }

        if (!string.IsNullOrWhiteSpace(observerEmail))
        {
            sharedRows.Add(("Observer email", observerEmail));
        }

        var body =
            $"<p>Hello,</p>{deathBanner}" +
            $"<p>{intro}</p>" +
            EmailTemplate.DetailTable(sharedRows) +
            string.Concat(saved.Select((sighting, index) => BuildAdminDigestGullHtml(sighting, index + 1)));

        return EmailTemplate.Wrap(subject, body);
    }

    private static string BuildAdminDigestGullHtml(SavedSighting sighting, int number)
    {
        var (bird, spotlog, photoCount, becameDead) = sighting;
        var ring = DisplayRing(bird);

        var rows = new List<(string Label, string Value)>
        {
            ("Ring", ring),
            ("Metal ring", bird.MetalRing),
        };

        if (!string.IsNullOrWhiteSpace(bird.Specie))
        {
            rows.Add(("Species", bird.Specie));
        }

        if (!string.IsNullOrWhiteSpace(spotlog.Notes))
        {
            rows.Add(("Notes", spotlog.Notes));
        }

        rows.Add(("Photos submitted", photoCount.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        var statusBadge = EmailTemplate.Badge(spotlog.IsAlive ? "Alive" : "Dead", danger: !spotlog.IsAlive);
        var deathNote = becameDead
            ? "<p style=\"margin:6px 0 0;font-weight:600;color:#d8452a;\">This gull has just been marked as dead.</p>"
            : string.Empty;

        return
            $"<p style=\"margin:22px 0 0;font-weight:600;\">Gull {number}: {System.Net.WebUtility.HtmlEncode(ring)} {statusBadge}</p>" +
            deathNote +
            EmailTemplate.DetailTable(rows);
    }

    private async Task PairEmailWithNameAsync(
        string? email, string? name, bool fromAccount, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(name))
        {
            return;
        }

        var paired = await this.dbContext.EmailContacts
            .FirstOrDefaultAsync(e => e.Address == email, cancellationToken);

        if (paired is not null)
        {
            // Anyone can type an address into the public form, so the first name given stands;
            // only the account that owns the address may correct it.
            if (fromAccount && paired.Name != name)
            {
                paired.Name = name;
                await this.dbContext.SaveChangesAsync(cancellationToken);
            }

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
            $"Ring {bird.ColourRingCode} is recorded as dead, so it cannot be reported as alive.");
    }

    /// <summary>
    /// The colour ring if the bird has one, otherwise the metal ring. Only for admin-facing
    /// surfaces (the admin notification email/table) — admins may see the metal ring in full.
    /// </summary>
    private static string DisplayRing(BirdBto bird) =>
        ColourRingCode.DisplayRing(bird.ColourRingColour, bird.ColourRingCode, bird.MetalRing);

    /// <summary>
    /// The colour ring if the bird has one, otherwise its PublicId — never the metal ring. For
    /// the subscriber-notification email, sent to members of the public.
    /// </summary>
    private static string DisplayRingPublic(BirdBto bird) =>
        ColourRingCode.PublicDisplayRing(bird.ColourRingColour, bird.ColourRingCode, bird.PublicId);

    /// <summary>
    /// Builds a link to the bird's public record page. Uses the colour ring code with the colour
    /// as a disambiguating query param, matching how the frontend resolves a reused colour ring
    /// (see LookupBirdQueryHandler) — rather than DisplayRing's combined "colour code" label,
    /// which isn't a valid search value on its own. Falls back to the bird's PublicId — never the
    /// metal ring — when it has no colour ring code, OR no recorded colour: a code with no colour
    /// isn't searchable by colour ring at all (FindByColourRingAsync excludes it), so a link built
    /// from the code alone would 404.
    /// </summary>
    private static string BuildBirdLink(BirdBto bird, string trimmedPublicUrl)
    {
        if (string.IsNullOrWhiteSpace(bird.ColourRingCode) || string.IsNullOrWhiteSpace(bird.ColourRingColour))
        {
            return $"{trimmedPublicUrl}/bird/{Uri.EscapeDataString(bird.PublicId)}";
        }

        return $"{trimmedPublicUrl}/bird/{Uri.EscapeDataString(bird.ColourRingCode)}?colour={Uri.EscapeDataString(bird.ColourRingColour)}";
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

        throw new SightingRuleException(
            ErrorCodes.SpeciesMismatch,
            $"Ring {bird.ColourRingCode} belongs to a {bird.Specie}, not a {GullSpeciesNames.ToDisplayName(selected)}. Change the species.");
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
                $"No {ringColour} ring with code {colourRingCode.Trim()} was found. Check the code and the ring colour.");
        }

        return bird;
    }
}
