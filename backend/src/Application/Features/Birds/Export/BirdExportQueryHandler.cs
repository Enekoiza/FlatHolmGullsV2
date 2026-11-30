namespace Application.Features.Birds.Export;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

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

        var spotlogs = await this.dbContext.Spotlogs.AsNoTracking()
            .Where(s => s.MetalRing == bird.MetalRing)
            .OrderBy(s => s.Ts)
            .ToListAsync(cancellationToken);

        return BirdExportModelFactory.Create(bird, spotlogs);
    }
}
