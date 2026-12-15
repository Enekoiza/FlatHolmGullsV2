namespace Application.Features.News;

using Application.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

/// <summary>
/// Deletes photo/embed files a news edit/delete stopped referencing — but only once nothing else
/// still needs them. A file name extracted from a news body is never enough on its own to prove
/// it's safe to delete: <c>/photos/</c> is shared with sighting photos (the sanitizer accepts any
/// <c>/photos/{name}</c>, not just ones this feature uploaded), and the same photo or embed can be
/// pasted into more than one news item.
/// </summary>
internal static class NewsAssetCleanup
{
    public static async Task DeletePhotosAsync(
        IApplicationDbContext dbContext,
        IPhotoStorage photoStorage,
        IEnumerable<string> candidateNames,
        int excludeNewsId,
        ILogger logger,
        CancellationToken cancellationToken)
    {
        foreach (var name in candidateNames)
        {
            // Never delete a photo the sighting-photo gallery owns. Both features share the same
            // storage/route, and a name alone can't tell them apart.
            var isSightingPhoto = await dbContext.Photos.AnyAsync(p => p.PhotoName == name, cancellationToken);
            if (isSightingPhoto)
            {
                continue;
            }

            if (await IsStillReferencedByAnotherNewsItemAsync(dbContext, name, excludeNewsId, cancellationToken))
            {
                continue;
            }

            // The news item is already committed and a news photo has no Photo row to hide, so a
            // file that cannot be removed is only disk waste: log it and carry on.
            try
            {
                await photoStorage.DeleteAsync(name, CancellationToken.None);
            }
            catch (IOException ex)
            {
                logger.LogWarning(ex, "Could not delete news photo {PhotoName}", name);
            }
        }
    }

    public static async Task DeleteEmbedsAsync(
        IApplicationDbContext dbContext,
        IEmbedStorage embedStorage,
        IEnumerable<string> candidateNames,
        int excludeNewsId,
        CancellationToken cancellationToken)
    {
        foreach (var name in candidateNames)
        {
            if (await IsStillReferencedByAnotherNewsItemAsync(dbContext, name, excludeNewsId, cancellationToken))
            {
                continue;
            }

            await embedStorage.DeleteAsync(name, CancellationToken.None);
        }
    }

    // A photo/embed pasted into two different news items (copying a <figure> block between
    // posts, or a client-side retry that publishes the same body twice) must survive as long as
    // any one of them still references it — checked against the current, committed state of
    // every *other* item, not just the one being edited/deleted.
    private static Task<bool> IsStillReferencedByAnotherNewsItemAsync(
        IApplicationDbContext dbContext, string name, int excludeNewsId, CancellationToken cancellationToken) =>
        dbContext.News.Where(n => n.Id != excludeNewsId).AnyAsync(n => n.Body.Contains(name), cancellationToken);
}
