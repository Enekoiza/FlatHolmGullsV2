namespace Application.Features.Admin.NotificationRecipients;

using Application.Abstractions;
using Application.Common.Exceptions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class AddNotificationRecipientCommandHandler
    : IRequestHandler<AddNotificationRecipientCommand, NotificationRecipientDto>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IDateTimeProvider clock;

    public AddNotificationRecipientCommandHandler(IApplicationDbContext dbContext, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.clock = clock;
    }

    public async Task<NotificationRecipientDto> Handle(
        AddNotificationRecipientCommand request, CancellationToken cancellationToken)
    {
        var email = request.Email.Trim();

        var alreadyExists = await this.dbContext.AdminNotificationRecipients
            .AnyAsync(r => r.Email == email, cancellationToken);

        if (alreadyExists)
        {
            throw new BadRequestException(
                ErrorCodes.RecipientAlreadyExists, "That email is already in the list.");
        }

        var recipient = new AdminNotificationRecipient
        {
            Email = email,
            IsActive = true,
            CreatedTs = this.clock.UtcNow,
        };

        this.dbContext.AdminNotificationRecipients.Add(recipient);
        await this.dbContext.SaveChangesAsync(cancellationToken);

        return new NotificationRecipientDto(recipient.Id, recipient.Email, recipient.IsActive, recipient.CreatedTs.ToBritishDate());
    }
}
