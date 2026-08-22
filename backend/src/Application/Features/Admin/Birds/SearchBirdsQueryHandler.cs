namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class SearchBirdsQueryHandler : IRequestHandler<SearchBirdsQuery, IReadOnlyList<AdminBirdDto>>
{
    // A bare ring fragment can match a lot of rows on a large table — this is an admin tool, not
    // a public lookup, but still shouldn't return an unbounded result set to render.
    private const int MaxResults = 50;

    private readonly IApplicationDbContext dbContext;

    public SearchBirdsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<AdminBirdDto>> Handle(SearchBirdsQuery request, CancellationToken cancellationToken)
    {
        var (withPrefix, withoutPrefix) = ColourRingCode.Variants(request.Search.Trim());

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b =>
                b.MetalRing.Contains(request.Search) ||
                (b.ColourRingCode != null && (b.ColourRingCode.Contains(withPrefix) || b.ColourRingCode.Contains(withoutPrefix))))
            .OrderByDescending(b => b.Ts)
            .ThenByDescending(b => b.MetalRing)
            .Take(MaxResults)
            .ToListAsync(cancellationToken);

        return birds.Select(MapBird).ToList();
    }

    private static AdminBirdDto MapBird(Domain.Entities.BirdBto bird) => new(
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
