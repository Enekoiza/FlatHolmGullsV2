namespace Application.Features.Sightings.SubmitBatch;

using Application.Features.Sightings.Submit;
using Domain.Enums;
using FluentValidation.Results;

/// <summary>One gull of a batch. The date, location and observer are shared by the whole batch.</summary>
/// <param name="Failures">
/// Problems found while reading the request. A gull with any of these is reported as failed
/// without affecting the others.
/// </param>
public sealed record BatchBird(
    Guid? SubmissionId,
    string ColourRingCode,
    string RingColour,
    SightingStatus Status,
    GullSpecies Species,
    string? Notes,
    IReadOnlyList<UploadedPhoto> Photos,
    IReadOnlyList<ValidationFailure> Failures);
