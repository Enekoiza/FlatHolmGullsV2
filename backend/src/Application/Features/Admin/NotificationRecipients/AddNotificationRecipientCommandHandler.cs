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

        try
        {
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException)
        {
            // Two concurrent adds for the same email raced past the AnyAsync check above and
            // both tried to insert — the unique index on Email caught the second one. Translate
            // it into the same friendly error the non-race path already gives, instead of a 500.
            foreach (var entry in this.dbContext.ChangeTracker.Entries().Where(e => e.State == EntityState.Added).ToList())
            {
                entry.State = EntityState.Detached;
            }

            throw new BadRequestException(
                ErrorCodes.RecipientAlreadyExists, "That email is already in the list.");
        }

        return new NotificationRecipientDto(recipient.Id, recipient.Email, recipient.IsActive, recipient.CreatedTs.ToBritishDate());
    }
}
