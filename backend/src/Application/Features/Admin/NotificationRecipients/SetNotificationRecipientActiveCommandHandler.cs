namespace Application.Features.Admin.NotificationRecipients;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class SetNotificationRecipientActiveCommandHandler : IRequestHandler<SetNotificationRecipientActiveCommand>
{
    private readonly IApplicationDbContext dbContext;

    public SetNotificationRecipientActiveCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(SetNotificationRecipientActiveCommand request, CancellationToken cancellationToken)
    {
        var recipient = await this.dbContext.AdminNotificationRecipients
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recipient is null)
        {
            return;
        }

        recipient.IsActive = request.IsActive;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
