namespace Application.Features.Sightings.Submit;

/// <summary>
/// Never the metal ring — the caller uses <see cref="PublicId"/>/<see cref="ColourRingCode"/> to
/// route to the bird's public record page, mirroring how <see cref="Birds.Lookup.BirdDetailsDto"/>
/// never exposes it either.
/// </summary>
public sealed record SubmitSightingResponse(
    int SpotId,
    string PublicId,
    string? ColourRingCode,
    string? ColourRingColour,
    IReadOnlyList<string> PhotoNames);
