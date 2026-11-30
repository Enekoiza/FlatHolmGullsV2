namespace Application.Features.Birds.Export;

using Application.Features.Sightings.SubmitBatch;
using MediatR;

/// <summary>
/// The public data of several birds, for one combined document. Identified by PublicId, for the
/// same reason as <see cref="BirdExportQuery"/>.
/// </summary>
public sealed record BirdBatchExportQuery(IReadOnlyList<string> PublicIds) : IRequest<IReadOnlyList<BirdExportModel>>
{
    // As many as one group of sightings can hold.
    public const int MaxBirds = SubmitSightingBatchCommand.MaxBirds;
}
