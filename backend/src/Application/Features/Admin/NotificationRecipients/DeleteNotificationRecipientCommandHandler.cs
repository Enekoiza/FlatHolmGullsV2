namespace Application.Features.Admin.NotificationRecipients;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteNotificationRecipientCommandHandler : IRequestHandler<DeleteNotificationRecipientCommand>
{
    private readonly IApplicationDbContext dbContext;

    public DeleteNotificationRecipientCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(DeleteNotificationRecipientCommand request, CancellationToken cancellationToken)
    {
        var recipient = await this.dbContext.AdminNotificationRecipients
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (recipient is null)
        {
            throw new NotFoundException(
                ErrorCodes.RecipientNotFound, "We couldn't find a notification recipient with that id.");
        }

        this.dbContext.AdminNotificationRecipients.Remove(recipient);
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
