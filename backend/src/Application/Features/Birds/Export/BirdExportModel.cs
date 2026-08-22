namespace Application.Features.Birds.Export;

public sealed record BirdExportModel(
    // The colour ring ("{colour} {code}") when the bird has one, its PublicId otherwise — never
    // the metal ring. This is what appears in the generated document itself (title, table cells)
    // and in its file name, both of which are visible to whoever downloads it.
    string DisplayRing,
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
