namespace Application.Features.Birds.Lookup;

public sealed record BirdRecord(
    BirdDetailsDto Bird,
    IReadOnlyList<SightingDto> Sightings,
    IReadOnlyList<PhotoDto> Photos);
