namespace Domain.Entities;

/// <summary>Marks a notification as seen by one admin. Absence of a row means it is still pending.</summary>
public sealed class NotificationRead
{
    public int NotificationId { get; set; }

    public required string UserId { get; set; }

    public DateTime ReadTs { get; set; }
}
