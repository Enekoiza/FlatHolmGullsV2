namespace Application.Features.News;

using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Shared.Formatting;

public sealed class CreateNewsCommandHandler : IRequestHandler<CreateNewsCommand, NewsItemDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;
    private readonly IHtmlSanitizer sanitizer;

    public CreateNewsCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock, IHtmlSanitizer sanitizer)
    {
        this.dbContext = dbContext;
        this.clock = clock;
        this.sanitizer = sanitizer;
    }

    public async Task<NewsItemDto> Handle(CreateNewsCommand request, CancellationToken cancellationToken)
    {
        var item = new NewsItem
        {
            Title = request.Title.Trim(),
            // Sanitized on the way in, not on the way out — every reader of this table
            // (this app's public page today, anything else in the future) then sees safe
            // markup, rather than relying on every consumer to remember to sanitize.
            Body = this.sanitizer.Sanitize(NewsBodyFormatter.AutoParagraph(request.Body)),
            CreatedTs = this.clock.UtcNow,
        };

        this.dbContext.News.Add(item);
        await this.dbContext.SaveChangesAsync(cancellationToken);

        return new NewsItemDto(item.Id, item.Title, item.Body, item.CreatedTs.ToBritishDate());
    }
}
