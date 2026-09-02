namespace Application.Features.Admin.Birds;

using System.Text.Json;
using Application.Abstractions;
using Application.Common;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class ClearBirdAliveOverrideCommandHandler : IRequestHandler<ClearBirdAliveOverrideCommand, AdminBirdDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IAuditLogger auditLogger;

    public ClearBirdAliveOverrideCommandHandler(IApplicationDbContext dbContext, IAuditLogger auditLogger)
    {
        this.dbContext = dbContext;
        this.auditLogger = auditLogger;
    }

    public async Task<AdminBirdDto> Handle(ClearBirdAliveOverrideCommand request, CancellationToken cancellationToken)
    {
        var bird = await this.dbContext.Birds
            .FirstOrDefaultAsync(b => b.MetalRing == request.MetalRing, cancellationToken);

        if (bird is null)
        {
            throw new NotFoundException(ErrorCodes.BirdNotFound, "We couldn't find a bird with that metal ring.");
        }

        if (bird.AliveManualOverride)
        {
            bird.AliveManualOverride = false;
            bird.AliveOverrideSetUtc = null;
            await this.dbContext.SaveChangesAsync(cancellationToken);
            await this.WriteAuditAsync(bird.MetalRing);
        }

        // Recompute now, in the same request, so the admin sees the derived value immediately
        // rather than whatever Alive happened to hold while the override was in place.
        await SpotlogAliveReconciler.ReconcileAsync(this.dbContext, [bird.MetalRing], cancellationToken);

        return new(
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

    private async Task WriteAuditAsync(string metalRing)
    {
        var json = JsonSerializer.Serialize(new { MetalRing = metalRing, Action = "ClearedAliveOverride" });

        // CancellationToken.None: the update this audits has already been committed above — a
        // client disconnect at this point must not cause the audit trail to lose it.
        await this.auditLogger.WriteAsync(
            new AuditEntry(
                Message: json,
                Type: "DataChange",
                Class: typeof(ClearBirdAliveOverrideCommand).FullName ?? nameof(ClearBirdAliveOverrideCommand),
                Method: "Handle"),
            CancellationToken.None);
    }
}
