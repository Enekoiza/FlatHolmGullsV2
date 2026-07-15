namespace Domain.Entities;

using Domain.Enums;

public sealed class Notification
{
    public int Id { get; set; }

    public NotificationType Type { get; set; }

    public string? MetalRing { get; set; }

    /// <summary>Display ring (e.g. "Blue F:J64"), stored so the notification stays readable on its own.</summary>
    public string? Ring { get; set; }

    public int? SpotId { get; set; }

    public DateTime CreatedTs { get; set; }
}
