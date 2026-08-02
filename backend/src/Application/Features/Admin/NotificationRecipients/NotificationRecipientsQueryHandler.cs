namespace Application.Features.Admin.NotificationRecipients;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed class NotificationRecipientsQueryHandler
    : IRequestHandler<NotificationRecipientsQuery, IReadOnlyList<NotificationRecipientDto>>
{
    private readonly IApplicationDbContext dbContext;

    public NotificationRecipientsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<IReadOnlyList<NotificationRecipientDto>> Handle(
        NotificationRecipientsQuery request, CancellationToken cancellationToken)
    {
        var recipients = await this.dbContext.AdminNotificationRecipients.AsNoTracking()
            .OrderByDescending(r => r.CreatedTs)
            .ToListAsync(cancellationToken);

        return recipients
            .Select(r => new NotificationRecipientDto(r.Id, r.Email, r.IsActive, r.CreatedTs.ToBritishDate()))
            .ToList();
    }
}
