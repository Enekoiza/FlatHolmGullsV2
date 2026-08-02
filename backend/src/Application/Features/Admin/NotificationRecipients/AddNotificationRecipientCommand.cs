namespace Application.Features.Admin.NotificationRecipients;

using MediatR;

public sealed record AddNotificationRecipientCommand(string Email) : IRequest<NotificationRecipientDto>;
