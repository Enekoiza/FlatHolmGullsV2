namespace Application.Features.Admin.Notifications;

public sealed record NotificationDto(
    int Id,
    string Type,
    string Message,
    string? Ring,
    string? MetalRing,
    int? SpotId,
    string CreatedDisplay);

public sealed record NotificationsResponse(IReadOnlyList<NotificationDto> Notifications, int Total);
