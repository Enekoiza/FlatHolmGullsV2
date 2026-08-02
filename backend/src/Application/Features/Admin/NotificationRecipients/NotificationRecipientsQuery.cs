namespace Application.Features.Admin.NotificationRecipients;

using MediatR;

public sealed record NotificationRecipientsQuery : IRequest<IReadOnlyList<NotificationRecipientDto>>;
