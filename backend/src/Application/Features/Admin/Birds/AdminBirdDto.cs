namespace Application.Features.Admin.Birds;

public sealed record AdminBirdDto(
    string MetalRing,
    string? ColourRingCode,
    string? ColourRingColour,
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc,
    string? RingedDateDisplay,
    bool AliveManualOverride,
    DateTime? AliveOverrideSetUtc);
