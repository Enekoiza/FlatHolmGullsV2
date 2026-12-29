namespace Application.Abstractions;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;

public interface IApplicationDbContext : IAsyncDisposable
{
    DatabaseFacade Database { get; }

    DbSet<BirdBto> Birds { get; }

    DbSet<Spotlog> Spotlogs { get; }

    DbSet<DeletedSubmission> DeletedSubmissions { get; }

    DbSet<Photo> Photos { get; }

    DbSet<EmailContact> EmailContacts { get; }

    DbSet<RingColour> RingColours { get; }

    DbSet<Visitor> Visitors { get; }

    DbSet<RingSubscriber> RingSubscribers { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<NotificationRead> NotificationReads { get; }

    DbSet<AdminNotificationRecipient> AdminNotificationRecipients { get; }

    DbSet<EmailPreferenceToken> EmailPreferenceTokens { get; }

    DbSet<NewsItem> News { get; }

    DbSet<UserProfile> UserProfiles { get; }

    DbSet<AccountToken> AccountTokens { get; }

    ChangeTracker ChangeTracker { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Re-reads a bird row under a database row lock (MySQL's <c>SELECT ... FOR UPDATE</c>),
    /// merging the fresh values into any already-tracked instance for this MetalRing. Must be
    /// called inside an active transaction (see <see cref="Database"/>.BeginTransactionAsync) —
    /// the lock is held until that transaction commits or rolls back. Used to serialize
    /// concurrent writers of the same bird's Alive status; see SightingRecorder.
    /// </summary>
    Task LockBirdForUpdateAsync(string metalRing, CancellationToken cancellationToken);
}
