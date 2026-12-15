namespace Application.Features.Admin.Spotlogs;

using System.Text.Json;
using Application.Abstractions;
using Application.Common;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteSpotlogCommandHandler : IRequestHandler<DeleteSpotlogCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IAuditLogger auditLogger;
    private readonly IDateTimeProvider clock;

    public DeleteSpotlogCommandHandler(
        IApplicationDbContext dbContext, IPhotoStorage photoStorage, IAuditLogger auditLogger, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.auditLogger = auditLogger;
        this.clock = clock;
    }

    public async Task Handle(DeleteSpotlogCommand request, CancellationToken cancellationToken)
    {
        var spotlog = await this.dbContext.Spotlogs
            .FirstOrDefaultAsync(s => s.SpotId == request.SpotId, cancellationToken);

        if (spotlog is null)
        {
            throw new NotFoundException(ErrorCodes.SpotlogNotFound, "We couldn't find a sighting with that id.");
        }

        var photos = await this.dbContext.Photos
            .Where(p => p.SpotId == request.SpotId)
            .ToListAsync(cancellationToken);

        // Built once, outside the delegate below: see the retry note there.
        var tombstone = spotlog.SubmissionId is { } submissionId
            ? new DeletedSubmission { SubmissionId = submissionId, DeletedTs = this.clock.UtcNow }
            : null;

        // A legacy spotlog may have no ring, or a ring with no bird row. There is no bird row to
        // lock (a retry racing it falls under the residual race described below), and
        // LockBirdForUpdateAsync (which uses FirstAsync) would throw.
        var ringToLock = spotlog.MetalRing is { } ring
            && await this.dbContext.Birds.AsNoTracking().AnyAsync(b => b.MetalRing == ring, cancellationToken)
                ? ring
                : null;

        // The public routes only hide a photo while its row says so; a file with no row is served.
        // So the photo files go first, with their rows hidden beforehand and removed in the
        // transaction below. If a file cannot be removed this throws PhotoFileDeletionException
        // with the spotlog and the hidden photo rows intact: nothing is served and the
        // administrator can simply retry.
        if (photos.Count > 0)
        {
            foreach (var photo in photos)
            {
                photo.IsHidden = true;
            }

            await this.dbContext.SaveChangesAsync(cancellationToken);

            foreach (var photo in photos)
            {
                try
                {
                    await this.photoStorage.DeleteAsync(photo.PhotoName, cancellationToken);
                }
                catch (IOException ex)
                {
                    throw new PhotoFileDeletionException(
                        ErrorCodes.PhotoFileNotDeleted,
                        "The sighting's photos are hidden but a photo file couldn't be removed. Please try again to finish deleting the sighting.",
                        ex);
                }
            }
        }

        // The execution strategy re-runs this whole delegate on a transient failure without
        // resetting the change tracker, and repeating the Remove/Add calls is safe. After a
        // failure before or during SaveChanges the entries are still Deleted/Added, so repeating
        // them changes nothing. If SaveChanges succeeded but the commit failed, the spotlog and
        // photos are Detached, and Remove re-attaches them as Deleted; the tombstone is
        // Unchanged, and Add marks it Added again. A fresh tombstone instance per attempt would
        // instead hit an identity conflict with the one already tracked. The tombstone check runs
        // on every attempt and detaches the tombstone when the row already exists, so the Add
        // below never repeats an insert that is already there. The delegate and the reconcile
        // below use CancellationToken.None: by now the photo files may already be gone, and a
        // client disconnect must not leave the spotlog public with hidden photo rows whose files
        // no longer exist (the same reason WriteAuditAsync ignores it).
        await this.dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await this.dbContext.Database.BeginTransactionAsync(CancellationToken.None);

            // Locks the bird row for the spotlog's current MetalRing. A submission locks the bird
            // it resolved from the colour ring it sent, so the two serialise only when those still
            // agree. If a colour ring was reassigned, or an admin changed the spotlog's ring or the
            // bird's colour ring, a retry that has already passed its in-lock tombstone check can
            // insert after this delete commits, recreating the sighting. The tombstone survives, so
            // later retries of that key are rejected, and deleting the recreated sighting again
            // succeeds (see below). That residual race is accepted rather than locking the key
            // itself in deletedsubmission, whose gap locks would risk deadlocks with concurrent
            // submissions.
            if (ringToLock is not null)
            {
                await this.dbContext.LockBirdForUpdateAsync(ringToLock, CancellationToken.None);
            }

            this.dbContext.Photos.RemoveRange(photos);
            this.dbContext.Spotlogs.Remove(spotlog);

            // Saved together with the removal, so there is never a moment at which the sighting
            // is gone and a retry of its submission is not yet blocked. A tombstone may already
            // exist for this key: a retry can recreate a deleted sighting in the race described
            // above, and deleting it again must still succeed.
            if (tombstone is not null)
            {
                var alreadyTombstoned = await this.dbContext.DeletedSubmissions.AsNoTracking()
                    .AnyAsync(d => d.SubmissionId == tombstone.SubmissionId, CancellationToken.None);

                if (alreadyTombstoned)
                {
                    this.dbContext.DeletedSubmissions.Entry(tombstone).State = EntityState.Detached;
                }
                else
                {
                    this.dbContext.DeletedSubmissions.Add(tombstone);
                }
            }

            await this.dbContext.SaveChangesAsync(CancellationToken.None);
            await transaction.CommitAsync(CancellationToken.None);
        });

        // The deleted spotlog might have been the one holding the bird's current Alive value —
        // re-derive it from whatever spotlog (if any) is now the most recent for this ring.
        if (spotlog.MetalRing is not null)
        {
            await SpotlogAliveReconciler.ReconcileAsync(this.dbContext, [spotlog.MetalRing], CancellationToken.None);
        }

        await this.WriteAuditAsync(request.SpotId, photos.Count);
    }

    private async Task WriteAuditAsync(int spotId, int photoCount)
    {
        var json = JsonSerializer.Serialize(new { SpotId = spotId, PhotosDeleted = photoCount });

        // CancellationToken.None: the delete this audits has already been committed above — a
        // client disconnect at this point must not cause the audit trail to lose it.
        await this.auditLogger.WriteAsync(
            new AuditEntry(
                Message: json,
                Type: "DataChange",
                Class: typeof(DeleteSpotlogCommand).FullName ?? nameof(DeleteSpotlogCommand),
                Method: "Handle"),
            CancellationToken.None);
    }
}
