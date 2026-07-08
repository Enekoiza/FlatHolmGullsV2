namespace Application.Features.Birds.Lookup;

public sealed record BirdDetailsDto(
    string MetalRing,
    string? Species,
    string? Sex,
    bool Alive,
    string? Age,
    string? ColourRingCode,
    string? ColourRingColour,
    string? ColourRingPosition,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc,
    string? RingedDateDisplay);
