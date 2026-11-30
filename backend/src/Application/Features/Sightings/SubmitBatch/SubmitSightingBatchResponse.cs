namespace Application.Features.Sightings.SubmitBatch;

/// <summary>One result per gull, in the order they were sent.</summary>
public sealed record SubmitSightingBatchResponse(IReadOnlyList<BatchSightingResult> Results);
