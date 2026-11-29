namespace Application.Features.Admin.Spotlogs;

using Application.Abstractions;
using Application.Features.Birds.Lookup;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class ListSpotlogsQueryHandler : IRequestHandler<ListSpotlogsQuery, IReadOnlyList<AdminSpotlogDto>>
{
    private readonly IApplicationDbContext dbContext;

    public ListSpotlogsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<AdminSpotlogDto>> Handle(ListSpotlogsQuery request, CancellationToken cancellationToken)
    {
        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing == request.MetalRing)
            .OrderByDescending(s => s.Ts)
            .ThenByDescending(s => s.SpotId)
            .ToListAsync(cancellationToken);

        var spotIds = spotlogs.Select(s => s.SpotId).ToList();

        var photos = await this.dbContext.Photos.AsNoTracking()
            .Where(p => p.SpotId != null && spotIds.Contains(p.SpotId.Value))
            .OrderBy(p => p.Id)
            .ToListAsync(cancellationToken);

        var photosBySpot = photos.ToLookup(p => p.SpotId!.Value, PhotoDto.From);

        return spotlogs
            .Select(s => new AdminSpotlogDto(
                s.SpotId,
                s.Ts,
                s.Ts.ToBritishDate(),
                s.SubmissionTs,
                s.Latitude,
                s.Longitude,
                s.Email,
                s.GridRef,
                s.PlaceName,
                s.Age,
                s.Notes,
                s.IsAlive,
                photosBySpot[s.SpotId].Count(),
                photosBySpot[s.SpotId].ToList()))
            .ToList();
    }
}
