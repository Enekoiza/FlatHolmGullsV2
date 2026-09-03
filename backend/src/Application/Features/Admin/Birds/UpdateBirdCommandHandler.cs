namespace Application.Features.Admin.Birds;

using System.Text.Json;
using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class UpdateBirdCommandHandler : IRequestHandler<UpdateBirdCommand, AdminBirdDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IAuditLogger auditLogger;
    private readonly IDateTimeProvider clock;

    public UpdateBirdCommandHandler(IApplicationDbContext dbContext, IAuditLogger auditLogger, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.auditLogger = auditLogger;
        this.clock = clock;
    }

    public async Task<AdminBirdDto> Handle(UpdateBirdCommand request, CancellationToken cancellationToken)
    {
        var bird = await this.dbContext.Birds
            .FirstOrDefaultAsync(b => b.MetalRing == request.MetalRing, cancellationToken);

        if (bird is null)
        {
            throw new NotFoundException(ErrorCodes.BirdNotFound, "We couldn't find a bird with that metal ring.");
        }

        bird.Sex = request.Sex;
        bird.Specie = request.Specie;

        // Alive is otherwise a value SpotlogAliveReconciler derives from spotlogs — an admin
        // actually changing it here is exactly what "manually set" means, so it must stick until
        // explicitly cleared (see ClearBirdAliveOverrideCommand), not get silently recalculated
        // away by the next spotlog add/edit/delete/import. Re-saving the form without touching
        // Alive must not itself set or extend an override that isn't already there.
        if (request.Alive != bird.Alive)
        {
            bird.AliveManualOverride = true;
            bird.AliveOverrideSetUtc = this.clock.UtcNow;
        }

        bird.Alive = request.Alive;
        bird.Age = request.Age;
        bird.ColourRingPosition = request.ColourRingPosition;
        // Normalized to upper-case so this never re-introduces the case-only duplicates
        // (e.g. "F:a1" vs "F:A1") that the sightings-import matcher had to be made
        // case-insensitive to tolerate — every ring in the database should be upper-case.
        bird.ColourRingCode = ColourRingCode.Normalize(request.ColourRingCode);
        // Trimmed for the same reason the code is normalized above: a stray " Red " would break
        // the exact-equality colour match ResolveBirdAsync/LookupBirdQueryHandler and the
        // sighting-email disambiguation link (?colour=...) rely on.
        bird.ColourRingColour = request.ColourRingColour?.Trim();
        bird.Latitude = request.Latitude;
        bird.Longitude = request.Longitude;
        bird.GridRef = request.GridRef;
        bird.PlaceName = request.PlaceName;
        bird.Ts = request.RingedDateUtc;

        // Captured before SaveChangesAsync — EF resets IsModified/OriginalValue once the save
        // succeeds, so this is the only point where "what changed" is still available.
        var changes = this.CaptureChanges(bird);

        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Only worth a log entry when something actually changed — re-saving identical values
        // (e.g. clicking Save without editing anything) shouldn't grow the audit log.
        if (changes.Count > 0)
        {
            await this.WriteAuditAsync(bird.MetalRing, changes);
        }

        return MapBird(bird);
    }

    private Dictionary<string, ChangedValue> CaptureChanges(BirdBto bird)
    {
        var entry = this.dbContext.ChangeTracker.Entries<BirdBto>()
            .First(e => ReferenceEquals(e.Entity, bird));

        return entry.Properties
            .Where(p => p.IsModified)
            .ToDictionary(p => p.Metadata.Name, p => new ChangedValue(p.OriginalValue, p.CurrentValue));
    }

    private async Task WriteAuditAsync(string metalRing, Dictionary<string, ChangedValue> changes)
    {
        var json = JsonSerializer.Serialize(new { MetalRing = metalRing, Changes = changes });

        // CancellationToken.None: the update this audits has already been committed above — a
        // client disconnect at this point must not cause the audit trail to lose it.
        await this.auditLogger.WriteAsync(
            new AuditEntry(
                Message: json,
                Type: "DataChange",
                Class: typeof(UpdateBirdCommand).FullName ?? nameof(UpdateBirdCommand),
                Method: "Handle"),
            CancellationToken.None);
    }

    private sealed record ChangedValue(object? Before, object? After);

    private static AdminBirdDto MapBird(BirdBto bird) => new(
        bird.MetalRing,
        bird.ColourRingCode,
        bird.ColourRingColour,
        bird.Sex,
        bird.Specie,
        bird.Alive,
        bird.Age,
        bird.ColourRingPosition,
        bird.Latitude,
        bird.Longitude,
        bird.GridRef,
        bird.PlaceName,
        bird.Ts,
        bird.Ts?.ToBritishDate(),
        bird.AliveManualOverride,
        bird.AliveOverrideSetUtc);
}
