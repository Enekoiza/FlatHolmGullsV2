namespace Application.Features.News;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteNewsCommandHandler : IRequestHandler<DeleteNewsCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IPhotoStorage photoStorage;
    private readonly IEmbedStorage embedStorage;

    public DeleteNewsCommandHandler(IApplicationDbContext dbContext, IPhotoStorage photoStorage, IEmbedStorage embedStorage)
    {
        this.dbContext = dbContext;
        this.photoStorage = photoStorage;
        this.embedStorage = embedStorage;
    }

    public async Task Handle(DeleteNewsCommand request, CancellationToken cancellationToken)
    {
        var item = await this.dbContext.News.FirstOrDefaultAsync(n => n.Id == request.Id, cancellationToken);

        if (item is null)
        {
            throw new NotFoundException(ErrorCodes.NewsNotFound, "We couldn't find a news item with that id.");
        }

        this.dbContext.News.Remove(item);
        await this.dbContext.SaveChangesAsync(cancellationToken);

        // Only after the row is actually gone — a failed SaveChangesAsync must not delete files a
        // post still references. Nothing else in the app tracks these files once uploaded (see
        // NewsBodyAssets), so a deleted post's photos/embeds would otherwise sit on disk forever.
        // CancellationToken.None: the DB delete has already committed, so a client disconnect at
        // this point must not leave the cleanup half-done.
        foreach (var name in NewsBodyAssets.ExtractPhotoNames(item.Body))
        {
            await this.photoStorage.DeleteAsync(name, CancellationToken.None);
        }

        foreach (var name in NewsBodyAssets.ExtractEmbedNames(item.Body))
        {
            await this.embedStorage.DeleteAsync(name, CancellationToken.None);
        }
    }
}
