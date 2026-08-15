namespace Application.Features.News;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class NewsQueryHandler : IRequestHandler<NewsQuery, IReadOnlyList<NewsItemDto>>
{
    // This is a public, anonymous, unauthenticated endpoint — capped like every other admin
    // listing endpoint so it can't grow into an unbounded response.
    private const int MaxItems = 200;

    private readonly IApplicationDbContext dbContext;

    public NewsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<NewsItemDto>> Handle(NewsQuery request, CancellationToken cancellationToken)
    {
        var items = await this.dbContext.News.AsNoTracking()
            .OrderByDescending(n => n.CreatedTs)
            .Take(MaxItems)
            .ToListAsync(cancellationToken);

        return items
            .Select(n => new NewsItemDto(n.Id, n.Title, n.Body, n.CreatedTs.ToBritishDate()))
            .ToList();
    }
}
