namespace Domain.Entities;

public sealed class BirdBto
{
    public required string MetalRing { get; set; }

    public string? Sex { get; set; }

    public string? Specie { get; set; }

    public bool Alive { get; set; }

    public string? Age { get; set; }

    public string? ColourRingCode { get; set; }

    public string? ColourRingColour { get; set; }

    public string? ColourRingPosition { get; set; }

    public decimal? Longitude { get; set; }

    public decimal? Latitude { get; set; }

    public string? GridRef { get; set; }

    public string? PlaceName { get; set; }

    public DateTime? Ts { get; set; }
}
