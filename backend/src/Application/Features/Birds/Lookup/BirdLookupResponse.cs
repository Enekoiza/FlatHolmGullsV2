namespace Application.Features.Birds.Lookup;

public sealed record BirdLookupResponse(IReadOnlyList<BirdRecord> Birds);
