namespace Application.Features.Admin.Notifications;

using Application.Abstractions;
using Domain.Enums;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class NotificationsQueryHandler : IRequestHandler<NotificationsQuery, NotificationsResponse>
{
    private readonly IApplicationDbContext dbContext;

    public NotificationsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<NotificationsResponse> Handle(NotificationsQuery request, CancellationToken cancellationToken)
    {
        var pending = await this.dbContext.Notifications.AsNoTracking()
            .Where(n => !this.dbContext.NotificationReads
                .Any(r => r.NotificationId == n.Id && r.UserId == request.UserId))
            .OrderByDescending(n => n.CreatedTs)
            .ToListAsync(cancellationToken);

        var dtos = pending
            .Select(n => new NotificationDto(
                n.Id,
                n.Type.ToString(),
                Describe(n.Type, n.Ring ?? n.MetalRing),
                n.Ring,
                n.MetalRing,
                n.SpotId,
                n.CreatedTs.ToBritishDateTime()))
            .ToList();

        return new(dtos, dtos.Count);
    }

    private static string Describe(NotificationType type, string? ring)
    {
        var name = string.IsNullOrWhiteSpace(ring) ? "A gull" : ring;
        return type switch
        {
            NotificationType.BirdReportedDead =>
                $"{name} was reported dead and is now marked as dead.",
            NotificationType.DeadBirdReportedAlive =>
                $"Someone tried to report {name} as alive, but it is marked as dead.",
            _ => $"{name} needs your attention.",
        };
    }
}
