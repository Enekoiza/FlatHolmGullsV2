namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class AdminOverviewQueryHandler : IRequestHandler<AdminOverviewQuery, AdminOverviewResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;

    public AdminOverviewQueryHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.clock = clock;
    }

    public async Task<AdminOverviewResponse> Handle(AdminOverviewQuery request, CancellationToken cancellationToken)
    {
        var ringedGulls = await this.dbContext.Birds.CountAsync(cancellationToken);
        var totalSightings = await this.dbContext.Spotlogs.CountAsync(cancellationToken);
        var observers = await this.dbContext.EmailContacts.CountAsync(cancellationToken);

        var weekAgo = this.clock.UtcNow.AddDays(-7);
        var distinctVisitorsLastWeek = await this.dbContext.Visitors
            .Where(v => v.Ts >= weekAgo && v.Ip != null)
            .Select(v => v.Ip)
            .Distinct()
            .CountAsync(cancellationToken);

        var monthAgo = this.clock.UtcNow.AddDays(-30);
        var sightingsLast30Days = await this.dbContext.Spotlogs
            .CountAsync(s => s.SubmissionTs >= monthAgo, cancellationToken);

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
}
