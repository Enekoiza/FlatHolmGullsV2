namespace Application.Features.News;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class UpdateNewsCommandHandler : IRequestHandler<UpdateNewsCommand, NewsItemDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IHtmlSanitizer sanitizer;

    public UpdateNewsCommandHandler(IApplicationDbContext dbContext, IHtmlSanitizer sanitizer)
    {
        this.dbContext = dbContext;
        this.sanitizer = sanitizer;
    }

    public async Task<NewsItemDto> Handle(UpdateNewsCommand request, CancellationToken cancellationToken)
    {
        var item = await this.dbContext.News.FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (item is null)
        {
            throw new NotFoundException(ErrorCodes.NewsNotFound, "We couldn't find a news item with that id.");
        }

        // CreatedTs is deliberately untouched — the card's signature is "the date it was added",
        // not the date it was last edited.
        item.Title = request.Title.Trim();
        item.Body = this.sanitizer.Sanitize(NewsBodyFormatter.AutoParagraph(request.Body));

        await this.dbContext.SaveChangesAsync(cancellationToken);

        return new NewsItemDto(item.Id, item.Title, item.Body, item.CreatedTs.ToBritishDate());
    }
}
