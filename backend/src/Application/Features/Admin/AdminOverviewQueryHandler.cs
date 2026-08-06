namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class AdminOverviewQueryHandler : IRequestHandler<AdminOverviewQuery, AdminOverviewResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IApplicationDbContextFactory dbContextFactory;
    private readonly IDateTimeProvider clock;

    public AdminOverviewQueryHandler(
        IApplicationDbContext dbContext, IApplicationDbContextFactory dbContextFactory, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.dbContextFactory = dbContextFactory;
        this.clock = clock;
    }

    public async Task<AdminOverviewResponse> Handle(AdminOverviewQuery request, CancellationToken cancellationToken)
    {
        var weekAgo = this.clock.UtcNow.AddDays(-7);
        var monthAgo = this.clock.UtcNow.AddDays(-30);

        // These five counts are independent of each other and of the "recent sightings" query
        // below — sequentially awaiting each one paid the latency of five separate round trips
        // to MySQL on every dashboard load. A single DbContext can't run concurrent queries, so
        // each runs against its own short-lived context from the factory.
        var (ringedGulls, totalSightings, observers, distinctVisitorsLastWeek, sightingsLast30Days) =
            await RunConcurrentlyAsync(
                (db, ct) => db.Birds.CountAsync(ct),
                (db, ct) => db.Spotlogs.CountAsync(ct),
                (db, ct) => db.EmailContacts.CountAsync(ct),
                (db, ct) => db.Visitors.Where(v => v.Ts >= weekAgo && v.Ip != null).Select(v => v.Ip).Distinct().CountAsync(ct),
                (db, ct) => db.Spotlogs.CountAsync(s => s.SubmissionTs >= monthAgo, ct),
                cancellationToken);

        var recentRaw = await this.dbContext.Spotlogs.AsNoTracking()
            .OrderByDescending(s => s.SubmissionTs)
            .Take(8)
            .Select(s => new
            {
                s.SpotId,
                s.Ts,
                s.Latitude,
                s.Longitude,
                s.PlaceName,
                s.Email,
                s.MetalRing,
            })
            .ToListAsync(cancellationToken);

        var metalRings = recentRaw
            .Where(r => r.MetalRing != null)
            .Select(r => r.MetalRing!)
            .Distinct()
            .ToList();
        var emails = recentRaw
            .Where(r => r.Email != null)
            .Select(r => r.Email!)
            .Distinct()
            .ToList();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => metalRings.Contains(b.MetalRing))
            .Select(b => new { b.MetalRing, b.ColourRingColour, b.ColourRingCode })
            .ToListAsync(cancellationToken);
        var birdMap = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        var contacts = await this.dbContext.EmailContacts.AsNoTracking()
            .Where(e => e.Address != null && emails.Contains(e.Address))
            .Select(e => new { e.Address, e.Name })
            .ToListAsync(cancellationToken);
        var nameMap = contacts
            .Where(c => c.Address != null)
            .GroupBy(c => c.Address!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

        var recent = recentRaw.Select(r =>
        {
            string? colourRingCode = null;
            string? ring = null;
            if (r.MetalRing != null && birdMap.TryGetValue(r.MetalRing, out var bird))
            {
                colourRingCode = bird.ColourRingCode;
                var colour = new[] { bird.ColourRingColour, bird.ColourRingCode }
                    .Where(part => !string.IsNullOrWhiteSpace(part));
                ring = string.Join(" ", colour);
            }

            if (string.IsNullOrWhiteSpace(ring))
            {
                ring = r.MetalRing;
            }

            string? observer = null;
            if (r.Email != null && nameMap.TryGetValue(r.Email, out var name))
            {
                observer = name;
            }

            observer ??= r.Email;

            return new RecentSightingDto(
                r.SpotId,
                r.Ts.ToBritishDate(),
                r.Latitude,
                r.Longitude,
                r.PlaceName,
                ring,
                observer,
                r.MetalRing,
                colourRingCode);
        }).ToList();

        return new(ringedGulls, totalSightings, observers, distinctVisitorsLastWeek, sightingsLast30Days, recent);
    }

    /// <summary>
    /// Runs five independent int-returning queries concurrently, each against its own
    /// short-lived <see cref="IApplicationDbContext"/> (a single context can't safely run more
    /// than one operation at a time). Every created context is disposed once its query
    /// completes, regardless of outcome.
    /// </summary>
    private async Task<(int, int, int, int, int)> RunConcurrentlyAsync(
        Func<IApplicationDbContext, CancellationToken, Task<int>> a,
        Func<IApplicationDbContext, CancellationToken, Task<int>> b,
        Func<IApplicationDbContext, CancellationToken, Task<int>> c,
        Func<IApplicationDbContext, CancellationToken, Task<int>> d,
        Func<IApplicationDbContext, CancellationToken, Task<int>> e,
        CancellationToken cancellationToken)
    {
        var results = await Task.WhenAll(
            this.RunAsync(a, cancellationToken),
            this.RunAsync(b, cancellationToken),
            this.RunAsync(c, cancellationToken),
            this.RunAsync(d, cancellationToken),
            this.RunAsync(e, cancellationToken));

        return (results[0], results[1], results[2], results[3], results[4]);
    }

    private async Task<int> RunAsync(
        Func<IApplicationDbContext, CancellationToken, Task<int>> query, CancellationToken cancellationToken)
    {
        var db = await this.dbContextFactory.CreateDbContextAsync(cancellationToken);
        await using (db)
        {
            return await query(db, cancellationToken);
        }
    }
}
