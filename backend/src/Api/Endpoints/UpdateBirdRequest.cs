namespace Api.Endpoints;

public sealed record UpdateBirdRequest(
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc);
