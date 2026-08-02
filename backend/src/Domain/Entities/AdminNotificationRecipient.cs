namespace Domain.Entities;

public sealed class AdminNotificationRecipient
{
    public int Id { get; set; }

    public required string Email { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedTs { get; set; }
}
