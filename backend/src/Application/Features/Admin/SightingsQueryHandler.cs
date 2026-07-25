namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class SightingsQueryHandler : IRequestHandler<SightingsQuery, IReadOnlyList<SightingRowDto>>
{
    private readonly IApplicationDbContext dbContext;

    public SightingsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<SightingRowDto>> Handle(SightingsQuery request, CancellationToken cancellationToken)
    {
        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .OrderByDescending(s => s.Ts)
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

        var metalRings = spotlogs
            .Where(s => s.MetalRing != null)
            .Select(s => s.MetalRing!)
            .Distinct()
            .ToList();
        var emails = spotlogs
            .Where(s => s.Email != null)
            .Select(s => s.Email!)
            .Distinct()
            .ToList();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => metalRings.Contains(b.MetalRing))
            .Select(b => new { b.MetalRing, b.ColourRingColour, b.ColourRingCode, b.Specie })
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

        return spotlogs.Select(s =>
        {
            string? ring = null;
            string? species = null;
            string? colourRingCode = null;
            if (s.MetalRing != null && birdMap.TryGetValue(s.MetalRing, out var bird))
            {
                var colour = new[] { bird.ColourRingColour, bird.ColourRingCode }
                    .Where(part => !string.IsNullOrWhiteSpace(part));
                ring = string.Join(" ", colour);
                species = bird.Specie;
                colourRingCode = bird.ColourRingCode;
            }

            if (string.IsNullOrWhiteSpace(ring))
            {
                ring = s.MetalRing;
            }

            string? observer = null;
            if (s.Email != null && nameMap.TryGetValue(s.Email, out var name))
            {
                observer = name;
            }

            return new SightingRowDto(
                s.SpotId,
                ring,
                species,
                s.Ts.ToBritishDate(),
                s.Ts.ToString("O"),
                s.Latitude,
                s.Longitude,
                s.PlaceName,
                observer,
                s.MetalRing,
                colourRingCode);
        }).ToList();
    }
}
