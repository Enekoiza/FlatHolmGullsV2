namespace Application.Features.Sightings.Submit;

using Domain.Enums;
using MediatR;

public sealed record SubmitSightingCommand(
    string ColourRingCode,
    string RingColour,
    SightingStatus Status,
    GullSpecies Species,
    DateOnly Date,
    decimal Latitude,
    decimal Longitude,
    string? ObserverName,
    string? Email,
    string? Notes,
    bool NotifyOnFutureSightings,
    IReadOnlyList<UploadedPhoto> Photos,
    Guid? SubmissionId = null,
    string? UserId = null) : IRequest<SubmitSightingResponse>;
