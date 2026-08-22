namespace Application.Common;

using Application.Abstractions;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// <see cref="Domain.Entities.BirdBto.Alive"/> is a derived value — it must always reflect
/// whichever of that bird's spotlogs currently has the latest <c>Ts</c>, unless an admin has set
/// it manually (<see cref="Domain.Entities.BirdBto.AliveManualOverride"/>), in which case it must
/// be left alone. Every write path that adds, edits, or removes a spotlog row (admin import,
/// admin edit, admin delete) has to re-derive it afterwards, or a bird can end up permanently
/// stuck in a stale Alive/Dead state that no longer corresponds to any spotlog on file — which
/// then also blocks legitimate public re-sightings (see
/// SubmitSightingCommandHandler.VerifyNotAlreadyDeadAsync).
/// </summary>
public static class SpotlogAliveReconciler
{
    public static async Task ReconcileAsync(
        IApplicationDbContext dbContext, IReadOnlyCollection<string> metalRings, CancellationToken cancellationToken)
    {
        if (metalRings.Count == 0)
        {
            return;
        }

        // Ordered so two reconciliations touching overlapping rings (e.g. a bulk import running
        // alongside an admin editing one of the same birds) always acquire their row locks in the
        // same order below — without this, they could deadlock each locking a different ring
        // first and then blocking on the other's.
        var touchedRings = metalRings.Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var birds = await dbContext.Birds
            .Where(b => touchedRings.Contains(b.MetalRing))
            .ToListAsync(cancellationToken);

        if (birds.Count == 0)
        {
            return;
        }

        await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            var changed = false;
            foreach (var bird in birds)
            {
                // A row lock serializes this against any concurrent writer of the same bird's
                // Alive status — most importantly SubmitSightingCommandHandler, which also locks
                // this row before writing. Without it, a reconciliation running concurrently with
                // a public sighting submission could compute its answer from a snapshot that's
                // already stale by the time it writes, silently clobbering the submission's
                // already-committed value with an older one.
                await dbContext.LockBirdForUpdateAsync(bird.MetalRing, cancellationToken);

                if (bird.AliveManualOverride)
                {
                    // An admin's manually-set Alive value always wins over anything a spotlog implies.
                    continue;
                }

                // Read only after the lock is held, not before — a "latest spotlog" read taken
                // before the lock can itself already be stale by the time this bird's row is
                // actually written (the same hazard SubmitSightingCommandHandler documents for
                // its own read of the latest existing sighting).
                var latest = await dbContext.Spotlogs.AsNoTracking()
                    .Where(s => s.MetalRing == bird.MetalRing)
                    .OrderByDescending(s => s.Ts)
                    .ThenByDescending(s => s.SubmissionTs)
                    .ThenByDescending(s => s.SpotId)
                    .Select(s => new { s.IsAlive })
                    .FirstOrDefaultAsync(cancellationToken);

                // A ring with no spotlogs left (the last one was just deleted) has no evidence
                // either way — leave Alive as it is rather than guessing.
                if (latest is not null && bird.Alive != latest.IsAlive)
                {
                    bird.Alive = latest.IsAlive;
                    changed = true;
                }
            }

            if (changed)
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });
    }
}
