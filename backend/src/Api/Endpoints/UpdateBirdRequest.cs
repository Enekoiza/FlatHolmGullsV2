namespace Api.Endpoints;

public sealed record UpdateBirdRequest(
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    string? ColourRingCode,
    string? ColourRingColour,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc);
