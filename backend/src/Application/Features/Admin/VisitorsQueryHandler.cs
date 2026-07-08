namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class VisitorsQueryHandler : IRequestHandler<VisitorsQuery, VisitorsResponse>
{
    private readonly IApplicationDbContext dbContext;

    public VisitorsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<VisitorsResponse> Handle(VisitorsQuery request, CancellationToken cancellationToken)
    {
        var total = await this.dbContext.Visitors.CountAsync(cancellationToken);

        var visitors = await this.dbContext.Visitors.AsNoTracking()
            .OrderByDescending(v => v.Ts)
            .Take(500)
            .ToListAsync(cancellationToken);

        var rows = visitors
            .Select(v => new VisitorDto(
                v.Id,
                v.Ip,
                v.Country,
                v.City,
                v.Ts.ToBritishDateTime(),
                v.Ts.ToString("O"),
                v.IsMobile,
                v.IsDataSubmitted,
                v.IsPhotoSubmitted,
                v.IsEmailSubmitted))
            .ToList();

        return new VisitorsResponse(total, rows);
    }
}
