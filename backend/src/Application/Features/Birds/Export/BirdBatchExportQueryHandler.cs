namespace Application.Features.Birds.Export;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class BirdBatchExportQueryHandler
    : IRequestHandler<BirdBatchExportQuery, IReadOnlyList<BirdExportModel>>
{
    private readonly IApplicationDbContext dbContext;

    public BirdBatchExportQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<BirdExportModel>> Handle(
        BirdBatchExportQuery request, CancellationToken cancellationToken)
    {
        var ids = request.PublicIds.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => ids.Contains(b.PublicId))
            .ToListAsync(cancellationToken);
        var byId = birds.ToDictionary(b => b.PublicId, StringComparer.OrdinalIgnoreCase);

        if (ids.Any(id => !byId.ContainsKey(id)))
        {
            throw new NotFoundException(ErrorCodes.BirdNotFound, "We couldn't find one of the birds you asked for.");
        }

        var rings = birds.Select(b => b.MetalRing).ToList();
        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing != null && rings.Contains(s.MetalRing))
            .OrderBy(s => s.Ts)
            .ToListAsync(cancellationToken);
        var byRing = spotlogs.ToLookup(s => s.MetalRing!, StringComparer.OrdinalIgnoreCase);

        return ids
            .Select(id => byId[id])
            .Select(bird => BirdExportModelFactory.Create(bird, byRing[bird.MetalRing]))
            .ToList();
    }
}
