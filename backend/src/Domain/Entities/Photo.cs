namespace Domain.Entities;

public sealed class Photo
{
    public int Id { get; set; }

    public required string PhotoName { get; set; }

    public string? MetalRing { get; set; }

    public int? SpotId { get; set; }
}
