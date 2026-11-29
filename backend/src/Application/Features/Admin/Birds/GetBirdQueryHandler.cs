namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class GetBirdQueryHandler : IRequestHandler<GetBirdQuery, AdminBirdDto>
{
    private readonly IApplicationDbContext dbContext;

    public GetBirdQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<AdminBirdDto> Handle(GetBirdQuery request, CancellationToken cancellationToken)
    {
        var bird = await this.dbContext.Birds.AsNoTracking()
            .FirstOrDefaultAsync(b => b.MetalRing == request.MetalRing, cancellationToken);

        if (bird is null)
        {
            throw new NotFoundException(ErrorCodes.BirdNotFound, "We couldn't find a bird with that metal ring.");
        }

        return MapBird(bird);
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
