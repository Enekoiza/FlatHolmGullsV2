namespace Application.Features.Admin.Spotlogs;

using System.Text.Json;
using Application.Abstractions;
using Application.Common;
using Application.Common.Exceptions;
using Application.Features.Birds.Lookup;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class UpdateSpotlogCommandHandler : IRequestHandler<UpdateSpotlogCommand, AdminSpotlogDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IAuditLogger auditLogger;

    public UpdateSpotlogCommandHandler(IApplicationDbContext dbContext, IAuditLogger auditLogger)
    {
        this.dbContext = dbContext;
        this.auditLogger = auditLogger;
    }

    public async Task<AdminSpotlogDto> Handle(UpdateSpotlogCommand request, CancellationToken cancellationToken)
    {
        var spotlog = await this.dbContext.Spotlogs
            .FirstOrDefaultAsync(s => s.SpotId == request.SpotId, cancellationToken);

        if (spotlog is null)
        {
            throw new NotFoundException(ErrorCodes.SpotlogNotFound, "We couldn't find a sighting with that id.");
        }

        spotlog.Ts = request.Ts;
        spotlog.SubmissionTs = request.SubmissionTs;
        spotlog.Latitude = request.Latitude;
        spotlog.Longitude = request.Longitude;
        spotlog.Email = request.Email;
        spotlog.GridRef = request.GridRef;
        spotlog.PlaceName = request.PlaceName;
        spotlog.Age = request.Age;
        spotlog.Notes = request.Notes;
        spotlog.IsAlive = request.IsAlive;

        // Captured before SaveChangesAsync — EF resets IsModified/OriginalValue once the save
        // succeeds, so this is the only point where "what changed" is still available.
        var changes = this.CaptureChanges(spotlog);

        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Ts or IsAlive may have just changed which spotlog is "most recent" for this ring —
        // re-derive the bird's Alive flag from whatever that now is.
        if (spotlog.MetalRing is not null)
        {
            await SpotlogAliveReconciler.ReconcileAsync(this.dbContext, [spotlog.MetalRing], cancellationToken);
        }

        // Only worth a log entry when something actually changed — re-saving identical values
        // (e.g. clicking Save without editing anything) shouldn't grow the audit log.
        if (changes.Count > 0)
        {
            await this.WriteAuditAsync(spotlog.SpotId, changes);
        }

        var photos = await this.dbContext.Photos.AsNoTracking()
            .Where(p => p.SpotId == spotlog.SpotId)
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);

        return MapSpotlog(spotlog, photos);
    }

    private Dictionary<string, ChangedValue> CaptureChanges(Spotlog spotlog)
    {
        var entry = this.dbContext.ChangeTracker.Entries<Spotlog>()
            .First(e => ReferenceEquals(e.Entity, spotlog));

        return entry.Properties
            .Where(p => p.IsModified)
            .ToDictionary(p => p.Metadata.Name, p => new ChangedValue(p.OriginalValue, p.CurrentValue));
    }

    private async Task WriteAuditAsync(int spotId, Dictionary<string, ChangedValue> changes)
    {
        var json = JsonSerializer.Serialize(new { SpotId = spotId, Changes = changes });

        // CancellationToken.None: the update this audits has already been committed above — a
        // client disconnect at this point must not cause the audit trail to lose it.
        await this.auditLogger.WriteAsync(
            new AuditEntry(
                Message: json,
                Type: "DataChange",
                Class: typeof(UpdateSpotlogCommand).FullName ?? nameof(UpdateSpotlogCommand),
                Method: "Handle"),
            CancellationToken.None);
    }

    private sealed record ChangedValue(object? Before, object? After);

    private static AdminSpotlogDto MapSpotlog(Spotlog spotlog, IReadOnlyList<Photo> photos) => new(
        spotlog.SpotId,
        spotlog.Ts,
        spotlog.Ts.ToBritishDate(),
        spotlog.SubmissionTs,
        spotlog.Latitude,
        spotlog.Longitude,
        spotlog.Email,
        spotlog.GridRef,
        spotlog.PlaceName,
        spotlog.Age,
        spotlog.Notes,
        spotlog.IsAlive,
        photos.Count,
        photos.Select(PhotoDto.From).ToList());
}
