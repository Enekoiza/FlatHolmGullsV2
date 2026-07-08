namespace Domain.Entities;

public sealed class Spotlog
{
    public int SpotId { get; set; }

    public DateTime Ts { get; set; }

    public DateTime SubmissionTs { get; set; }

    public decimal Longitude { get; set; }

    public decimal Latitude { get; set; }

    public string? Email { get; set; }

    public string? GridRef { get; set; }

    public string? PlaceName { get; set; }

    public string? Age { get; set; }

    public string? MetalRing { get; set; }

    public string? Notes { get; set; }

    public bool IsAlive { get; set; }
}
