namespace Application.Features.Admin.Spotlogs;

using Application.Abstractions;
using MediatR;

/// <summary>
/// Edits the mutable fields of a sighting row. Deliberately excludes SpotId (the row's identity)
/// and MetalRing (which bird the sighting belongs to) — reassigning a sighting to a different
/// bird is out of scope for this admin data-correction flow.
/// </summary>
public sealed record UpdateSpotlogCommand(
    int SpotId,
    DateTime Ts,
    DateTime? SubmissionTs,
    decimal Latitude,
    decimal Longitude,
    string? Email,
    string? GridRef,
    string? PlaceName,
    string? Age,
    string? Notes,
    bool IsAlive) : IRequest<AdminSpotlogDto>, ISelfAudited;
