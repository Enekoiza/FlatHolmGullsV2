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

        // Database rows are the source of truth; file cleanup below is best-effort (mirrors
        // SubmitSightingCommandHandler.DeleteStoredPhotosAsync) — a file left behind after the DB
        // rows are gone is just disk waste, but a DB row left behind after a file is gone would
        // 404 every time it's viewed. Delete the DB rows first, then the files.
        this.dbContext.Photos.RemoveRange(photos);
        this.dbContext.Spotlogs.Remove(spotlog);

        // Saved together with the removal, so there is never a moment at which the sighting is
        // gone and a retry of its submission is not yet blocked.
        if (spotlog.SubmissionId is { } submissionId)
        {
            this.dbContext.DeletedSubmissions.Add(
                new DeletedSubmission { SubmissionId = submissionId, DeletedTs = this.clock.UtcNow });
        }

        await this.dbContext.SaveChangesAsync(cancellationToken);

        // The deleted spotlog might have been the one holding the bird's current Alive value —
        // re-derive it from whatever spotlog (if any) is now the most recent for this ring.
        if (spotlog.MetalRing is not null)
        {
            await SpotlogAliveReconciler.ReconcileAsync(this.dbContext, [spotlog.MetalRing], cancellationToken);
        }

        foreach (var photo in photos)
        {
            await this.photoStorage.DeleteAsync(photo.PhotoName, cancellationToken);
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
