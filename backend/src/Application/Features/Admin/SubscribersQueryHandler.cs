namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class SubscribersQueryHandler : IRequestHandler<SubscribersQuery, IReadOnlyList<SubscriberDto>>
{
    private readonly IApplicationDbContext dbContext;

    public SubscribersQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SubscriberDto>> Handle(SubscribersQuery request, CancellationToken cancellationToken)
    {
        // Same defensive cap VisitorsQueryHandler uses — this admin list has no pagination UI,
        // so an unbounded query would eventually load the whole table into memory on every view.
        var subscribers = await this.dbContext.RingSubscribers.AsNoTracking()
            .OrderByDescending(r => r.CreatedTs)
            .Take(500)
            .ToListAsync(cancellationToken);

        var metalRings = subscribers.Select(r => r.MetalRing).Distinct().ToList();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => metalRings.Contains(b.MetalRing))
            .Select(b => new { b.MetalRing, b.ColourRingColour, b.ColourRingCode })
            .ToListAsync(cancellationToken);
        var birdMap = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        var emails = subscribers.Select(r => r.Email).Distinct().ToList();
        var contacts = await this.dbContext.EmailContacts.AsNoTracking()
            .Where(e => e.Address != null && emails.Contains(e.Address))
            .Select(e => new { e.Address, e.Name })
            .ToListAsync(cancellationToken);
        var nameMap = contacts
            .Where(c => c.Address != null)
            .GroupBy(c => c.Address!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First().Name, StringComparer.OrdinalIgnoreCase);

        return subscribers
            .Select(r =>
            {
                var ring = r.MetalRing;
                if (birdMap.TryGetValue(r.MetalRing, out var bird))
                {
                    var colour = string.Join(" ", new[] { bird.ColourRingColour, bird.ColourRingCode }
                        .Where(part => !string.IsNullOrWhiteSpace(part)));
                    if (!string.IsNullOrWhiteSpace(colour))
                    {
                        ring = colour;
                    }
                }

                var name = nameMap.GetValueOrDefault(r.Email);

                return new SubscriberDto(
                    r.Id,
                    ring,
                    r.MetalRing,
                    name,
                    r.Email,
                    r.CreatedTs.ToBritishDate(),
                    r.IsActive);
            })
            .ToList();
    }
}
