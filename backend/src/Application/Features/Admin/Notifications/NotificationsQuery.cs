namespace Application.Features.Admin.Notifications;

using MediatR;

/// <summary>Notifications this admin has not marked as read yet.</summary>
public sealed record NotificationsQuery(string UserId) : IRequest<NotificationsResponse>;
