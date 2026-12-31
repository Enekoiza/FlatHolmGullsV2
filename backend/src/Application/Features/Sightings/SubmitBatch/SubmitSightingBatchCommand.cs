namespace Application.Features.Sightings.SubmitBatch;

using MediatR;

public sealed record SubmitSightingBatchCommand(
    DateOnly Date,
    decimal Latitude,
    decimal Longitude,
    string? ObserverName,
    string? Email,
    bool NotifyOnFutureSightings,
    IReadOnlyList<BatchBird> Birds,
    string? UserId = null) : IRequest<SubmitSightingBatchResponse>
{
    public const int MaxBirds = 50;
}
