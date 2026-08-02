namespace Application.Features.Admin.NotificationRecipients;

using MediatR;

public sealed record SetNotificationRecipientActiveCommand(int Id, bool IsActive) : IRequest;
