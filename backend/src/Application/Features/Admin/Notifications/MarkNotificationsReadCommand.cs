namespace Application.Features.Admin.Notifications;

using MediatR;

/// <summary>Marks the given notifications as read for this admin. Empty means "all pending".</summary>
public sealed record MarkNotificationsReadCommand(string UserId, IReadOnlyList<int> Ids) : IRequest;
