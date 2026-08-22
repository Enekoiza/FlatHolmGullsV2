namespace Application.Common;

using Application.Abstractions;
using Domain.Entities;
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

        var birdsByRing = (await dbContext.Birds
                .Where(b => touchedRings.Contains(b.MetalRing))
                .ToListAsync(cancellationToken))
            .ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        if (birdsByRing.Count == 0)
        {
            return;
        }

        await dbContext.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

            // Phase 1: acquire every row lock first, walking `touchedRings` (not the birds query's
            // own row order, which MySQL is free to return in any order) so two concurrent
            // reconciliations over an overlapping ring set always lock in the same sequence.
            //
            // This also closes a second hazard beyond deadlocking: under the server's default
            // REPEATABLE READ, a transaction's consistent-read snapshot is fixed at its first
            // *non-locking* SELECT — a SELECT ... FOR UPDATE doesn't establish it. If the plain
            // "latest spotlog" read for bird #1 ran before bird #2's lock was acquired, that read
            // would pin the snapshot before bird #2's concurrent writer (e.g. a public sighting
            // submission also taking this same row lock) had a chance to either commit or block
            // on us — so bird #2's own "latest spotlog" read, even though taken after its lock is
            // held, could still miss a spotlog that writer just inserted. Locking every row before
            // any plain read starts guarantees each such writer has either fully committed already
            // or is now blocked behind us, so the snapshot established once plain reads begin
            // below reflects every commit that could possibly still matter.
            foreach (var ring in touchedRings)
            {
                if (birdsByRing.ContainsKey(ring))
                {
                    await dbContext.LockBirdForUpdateAsync(ring, cancellationToken);
                }
            }

            // Phase 2: now that every relevant row is locked, derive and apply each bird's Alive
            // value from its current latest spotlog.
            foreach (var ring in touchedRings)
            {
                if (!birdsByRing.TryGetValue(ring, out var bird))
                {
                    continue;
                }

                if (bird.AliveManualOverride)
                {
                    // An admin's manually-set Alive value always wins over anything a spotlog implies.
                    continue;
                }

                var latest = await dbContext.Spotlogs.AsNoTracking()
                    .Where(s => s.MetalRing == ring)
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
                }
            }

            // Based on the change tracker rather than an explicit flag: LockBirdForUpdateAsync's
            // CurrentValues.SetValues merge (see FlatHolmGullsDbContext) can itself mark a bird
            // Modified if any of its columns changed since the pre-transaction load above, even
            // for a bird whose Alive value this method leaves untouched. Deciding whether to save
            // from an explicit flag could leave such an entity sitting Modified in the shared,
            // request-scoped change tracker after this transaction commits and its locks release —
            // so a later, unrelated SaveChangesAsync in the same request (e.g.
            // ImportSpotlogsCommandHandler's observer-name pairing, which runs right after this
            // call) would flush it outside this method's transaction and lock entirely.
            if (dbContext.ChangeTracker.Entries<BirdBto>().Any(e => e.State == EntityState.Modified))
            {
                await dbContext.SaveChangesAsync(cancellationToken);
            }

            await transaction.CommitAsync(cancellationToken);
        });
    }
}
