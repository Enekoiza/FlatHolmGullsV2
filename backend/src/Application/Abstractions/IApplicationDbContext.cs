namespace Application.Abstractions;

using Domain.Entities;
using Microsoft.EntityFrameworkCore;

public interface IApplicationDbContext
{
    DbSet<BirdBto> Birds { get; }

    DbSet<Spotlog> Spotlogs { get; }

    DbSet<Photo> Photos { get; }

    DbSet<EmailContact> EmailContacts { get; }

    DbSet<RingColour> RingColours { get; }

    DbSet<Visitor> Visitors { get; }

    DbSet<RingSubscriber> RingSubscribers { get; }

    DbSet<Notification> Notifications { get; }

    DbSet<NotificationRead> NotificationReads { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
