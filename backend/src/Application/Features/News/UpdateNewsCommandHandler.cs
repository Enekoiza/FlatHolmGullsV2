namespace Application.Features.News;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.Errors;
using Shared.Formatting;

public sealed class UpdateNewsCommandHandler : IRequestHandler<UpdateNewsCommand, NewsItemDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IHtmlSanitizer sanitizer;
    private readonly IPhotoStorage photoStorage;
    private readonly IEmbedStorage embedStorage;
    private readonly ILogger<UpdateNewsCommandHandler> logger;

    public UpdateNewsCommandHandler(
        IApplicationDbContext dbContext,
        IHtmlSanitizer sanitizer,
        IPhotoStorage photoStorage,
        IEmbedStorage embedStorage,
        ILogger<UpdateNewsCommandHandler> logger)
    {
        this.dbContext = dbContext;
        this.sanitizer = sanitizer;
        this.photoStorage = photoStorage;
        this.embedStorage = embedStorage;
        this.logger = logger;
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
        // OrdinalIgnoreCase to match the HashSets NewsBodyAssets builds — Except defaults to
        // ordinal comparison regardless of the source set's own comparer. NewsAssetCleanup then
        // further checks the sighting-photo table and every other news item before actually
        // deleting anything, since a name dropped from this body might still be needed elsewhere.
        // CancellationToken.None: the edit has already committed, so this cleanup shouldn't be
        // left half-done by a client disconnect.
        var droppedPhotoNames = NewsBodyAssets.ExtractPhotoNames(previousBody)
            .Except(NewsBodyAssets.ExtractPhotoNames(item.Body), StringComparer.OrdinalIgnoreCase);
        await NewsAssetCleanup.DeletePhotosAsync(
            this.dbContext, this.photoStorage, droppedPhotoNames, item.Id, this.logger, CancellationToken.None);

        var droppedEmbedNames = NewsBodyAssets.ExtractEmbedNames(previousBody)
            .Except(NewsBodyAssets.ExtractEmbedNames(item.Body), StringComparer.OrdinalIgnoreCase);
        await NewsAssetCleanup.DeleteEmbedsAsync(
            this.dbContext, this.embedStorage, droppedEmbedNames, item.Id, CancellationToken.None);

        return new NewsItemDto(item.Id, item.Title, item.Body, item.CreatedTs.ToBritishDate());
    }
}
