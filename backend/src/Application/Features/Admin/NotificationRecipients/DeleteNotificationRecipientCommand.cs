namespace Application.Features.Admin.NotificationRecipients;

using MediatR;

public sealed record DeleteNotificationRecipientCommand(int Id) : IRequest;
