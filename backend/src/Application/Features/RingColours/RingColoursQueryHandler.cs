namespace Application.Features.RingColours;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class RingColoursQueryHandler : IRequestHandler<RingColoursQuery, IReadOnlyList<RingColourDto>>
{
    private readonly IApplicationDbContext dbContext;

    public RingColoursQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RingColourDto>> Handle(RingColoursQuery request, CancellationToken cancellationToken)
    {
        return await this.dbContext.RingColours.AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new RingColourDto(c.Name, c.Enabled, c.SortOrder))
            .ToListAsync(cancellationToken);
    }
}
