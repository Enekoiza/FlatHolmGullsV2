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
    private readonly IPhotoStorage photoStorage;
    private readonly IEmbedStorage embedStorage;

    public UpdateNewsCommandHandler(
        IApplicationDbContext dbContext, IHtmlSanitizer sanitizer, IPhotoStorage photoStorage, IEmbedStorage embedStorage)
    {
        this.dbContext = dbContext;
        this.sanitizer = sanitizer;
        this.photoStorage = photoStorage;
        this.embedStorage = embedStorage;
    }

    public async Task<NewsItemDto> Handle(UpdateNewsCommand request, CancellationToken cancellationToken)
    {
        var item = await this.dbContext.News.FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (item is null)
        {
            throw new NotFoundException(ErrorCodes.NewsNotFound, "We couldn't find a news item with that id.");
        }

        var previousBody = item.Body;

        // CreatedTs is deliberately untouched — the card's signature is "the date it was added",
        // not the date it was last edited.
        item.Title = request.Title.Trim();
        item.Body = this.sanitizer.Sanitize(NewsBodyFormatter.AutoParagraph(request.Body));

        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Only a photo/embed the previous body referenced and the new one dropped — one still in
        // both bodies (the common case: editing text around an existing photo) must survive.
        // CancellationToken.None: the edit has already committed, so this cleanup shouldn't be
        // left half-done by a client disconnect.
        foreach (var name in NewsBodyAssets.ExtractPhotoNames(previousBody).Except(NewsBodyAssets.ExtractPhotoNames(item.Body)))
        {
            await this.photoStorage.DeleteAsync(name, CancellationToken.None);
        }

        foreach (var name in NewsBodyAssets.ExtractEmbedNames(previousBody).Except(NewsBodyAssets.ExtractEmbedNames(item.Body)))
        {
            await this.embedStorage.DeleteAsync(name, CancellationToken.None);
        }

        return new NewsItemDto(item.Id, item.Title, item.Body, item.CreatedTs.ToBritishDate());
    }
}
