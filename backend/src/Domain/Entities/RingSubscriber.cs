namespace Domain.Entities;

public sealed class RingSubscriber
{
    public int Id { get; set; }

    public required string MetalRing { get; set; }

    public required string Email { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTime CreatedTs { get; set; }
}
