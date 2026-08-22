namespace Application.Features.Sightings.Submit;

/// <summary>
/// Never the metal ring — the caller uses <see cref="PublicId"/> to route to the bird's public
/// record page (which then redirects to its colour-ring URL if it has one), mirroring how
/// <see cref="Birds.Lookup.BirdDetailsDto"/> never exposes it either.
/// </summary>
public sealed record SubmitSightingResponse(int SpotId, string PublicId, IReadOnlyList<string> PhotoNames);
