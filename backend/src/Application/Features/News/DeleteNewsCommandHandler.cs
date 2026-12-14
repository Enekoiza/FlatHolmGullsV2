namespace Application.Features.News;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Shared.Errors;

public sealed class DeleteNewsCommandHandler : IRequestHandler<DeleteNewsCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IEmbedStorage embedStorage;
    private readonly ILogger<DeleteNewsCommandHandler> logger;

    public DeleteNewsCommandHandler(IApplicationDbContext dbContext, IPhotoStorage photoStorage, IEmbedStorage embedStorage, ILogger<DeleteNewsCommandHandler> logger)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.embedStorage = embedStorage;
        this.logger = logger;
    }

    public async Task Handle(DeleteNewsCommand request, CancellationToken cancellationToken)
    {
        var item = await this.dbContext.News.FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (item is null)
        {
            throw new NotFoundException(ErrorCodes.NewsNotFound, "We couldn't find a news item with that id.");
        }

        var id = item.Id;
        this.dbContext.News.Remove(item);
        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Only after the row is actually gone — a failed SaveChangesAsync must not delete files a
        // post still references. Nothing else in the app tracks these files once uploaded (see
        // NewsBodyAssets), so a deleted post's photos/embeds would otherwise sit on disk forever —
        // but NewsAssetCleanup still checks the sighting-photo table and every other news item
        // first, since a name alone doesn't prove this post was the only thing using it.
        // CancellationToken.None: the DB delete has already committed, so a client disconnect at
        // this point must not leave the cleanup half-done.
        await NewsAssetCleanup.DeletePhotosAsync(
            this.dbContext, this.photoStorage, NewsBodyAssets.ExtractPhotoNames(item.Body), id, this.logger, CancellationToken.None);
        await NewsAssetCleanup.DeleteEmbedsAsync(
            this.dbContext, this.embedStorage, NewsBodyAssets.ExtractEmbedNames(item.Body), id, CancellationToken.None);
    }
}
