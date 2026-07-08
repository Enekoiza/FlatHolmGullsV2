namespace Application.Features.Birds.Export;

public sealed record BirdExportModel(
    string MetalRing,
    string? Specie,
    string? Sex,
    string? RingedDateDisplay,
    string? Age,
    string? ColourRingColour,
    string? ColourRingCode,
    string? ColourRingPosition,
    bool Alive,
    string? PlaceName,
    decimal? Latitude,
    decimal? Longitude,
    IReadOnlyList<BirdExportSighting> Sightings);

public sealed record BirdExportSighting(
    string? DateDisplay,
    string? PlaceName,
    decimal Latitude,
    decimal Longitude,
    string? Age,
    bool Alive);
