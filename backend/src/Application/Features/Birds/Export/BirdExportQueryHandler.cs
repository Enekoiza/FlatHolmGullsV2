namespace Application.Features.Birds.Export;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class BirdExportQueryHandler : IRequestHandler<BirdExportQuery, BirdExportModel>
{
    private readonly IApplicationDbContext dbContext;

    public BirdExportQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<BirdExportModel> Handle(BirdExportQuery request, CancellationToken cancellationToken)
    {
        var bird = await this.dbContext.Birds.AsNoTracking()
            .FirstOrDefaultAsync(b => b.PublicId == request.PublicId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.BirdNotFound, "We couldn't find a bird matching that search.");

        var sightings = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing == bird.MetalRing)
            .OrderBy(s => s.Ts)
            .Select(s => new BirdExportSighting(
                s.Ts.ToBritishDate(),
                s.PlaceName,
                s.Latitude,
                s.Longitude,
                s.Age,
                s.IsAlive))
            .ToListAsync(cancellationToken);

        return new BirdExportModel(
            ColourRingCode.PublicDisplayRing(bird.ColourRingColour, bird.ColourRingCode, bird.PublicId),
            bird.Specie,
            bird.Sex,
            bird.Ts?.ToBritishDate(),
            bird.Age,
            bird.ColourRingColour,
            bird.ColourRingCode,
            bird.ColourRingPosition,
            bird.Alive,
            bird.PlaceName,
            bird.Latitude,
            bird.Longitude,
            sightings);
    }
}
