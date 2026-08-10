namespace Application.Common;

using Application.Abstractions;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// <see cref="Domain.Entities.BirdBto.Alive"/> is a derived value — it must always reflect
/// whichever of that bird's spotlogs currently has the latest <c>Ts</c>. Every write path that
/// adds, edits, or removes a spotlog row (admin import, admin edit, admin delete) has to
/// re-derive it afterwards, or a bird can end up permanently stuck in a stale Alive/Dead state
/// that no longer corresponds to any spotlog on file — which then also blocks legitimate public
/// re-sightings (see SubmitSightingCommandHandler.VerifyNotAlreadyDeadAsync).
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

        var touchedRings = metalRings.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var candidates = await dbContext.Spotlogs.AsNoTracking()
            .Where(s => touchedRings.Contains(s.MetalRing!))
            .OrderByDescending(s => s.Ts)
            .ThenByDescending(s => s.SubmissionTs)
            .ThenByDescending(s => s.SpotId)
            .ToListAsync(cancellationToken);

        var latestByRing = candidates
            .GroupBy(s => s.MetalRing!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var birds = await dbContext.Birds
            .Where(b => touchedRings.Contains(b.MetalRing))
            .ToListAsync(cancellationToken);

        var changed = false;
        foreach (var bird in birds)
        {
            // A ring with no spotlogs left (the last one was just deleted) has no evidence
            // either way — leave Alive as it is rather than guessing.
            if (latestByRing.TryGetValue(bird.MetalRing, out var latest) && bird.Alive != latest.IsAlive)
            {
                bird.Alive = latest.IsAlive;
                changed = true;
            }
        }

        if (changed)
        {
            await dbContext.SaveChangesAsync(cancellationToken);
        }
    }
}
