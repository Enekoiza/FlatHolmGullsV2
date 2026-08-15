namespace Application.Features.Admin.Notifications;

using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class MarkNotificationsReadCommandHandler : IRequestHandler<MarkNotificationsReadCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;

    public MarkNotificationsReadCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.clock = clock;
    }

    public async Task Handle(MarkNotificationsReadCommand request, CancellationToken cancellationToken)
    {
        // No ids means "mark everything currently pending for this admin".
        var target = this.dbContext.Notifications.AsNoTracking()
            .Where(n => !this.dbContext.NotificationReads
                .Any(r => r.NotificationId == n.Id && r.UserId == request.UserId));

        if (request.Ids.Count > 0)
        {
            target = target.Where(n => request.Ids.Contains(n.Id));
        }

        var ids = await target.Select(n => n.Id).ToListAsync(cancellationToken);
        if (ids.Count == 0)
        {
            return;
        }

        var now = this.clock.UtcNow;
        foreach (var id in ids)
        {
            this.dbContext.NotificationReads.Add(new NotificationRead
            {
                NotificationId = id,
                UserId = request.UserId,
                ReadTs = now,
            });
        }

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two "mark as read" requests for the same admin raced on the (NotificationId,
            // UserId) primary key — the poll-and-click overlap this composite key exists to
            // prevent. Either way the notification ends up marked read, so this isn't an error.
            // The failed Added entries must be detached, or AuditBehaviour's later
            // SaveChangesAsync on this same scoped DbContext re-attempts (and re-fails on) them.
            this.DetachAddedEntries();

            // Only one row in the batch typically collides — with an overlapping "mark all"
            // from two requests, the vast majority of ids are NOT the ones that raced. Retrying
            // one row at a time (instead of giving up on the whole batch) means those
            // non-conflicting ids still get marked here rather than staying pending until the
            // admin's next click.
            foreach (var id in ids)
            {
                this.dbContext.NotificationReads.Add(new NotificationRead
                {
                    NotificationId = id,
                    UserId = request.UserId,
                    ReadTs = now,
                });

                try
                {
                    await this.dbContext.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException)
                {
                    this.DetachAddedEntries();
                }
            }
        }
    }

    private void DetachAddedEntries()
    {
        foreach (var entry in this.dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
        {
            entry.State = EntityState.Detached;
        }
    }
}
