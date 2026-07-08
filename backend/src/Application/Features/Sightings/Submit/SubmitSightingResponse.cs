namespace Application.Features.Sightings.Submit;

public sealed record SubmitSightingResponse(int SpotId, string MetalRing, IReadOnlyList<string> PhotoNames);
