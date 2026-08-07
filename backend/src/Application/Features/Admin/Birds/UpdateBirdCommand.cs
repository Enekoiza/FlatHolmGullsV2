namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using MediatR;

/// <summary>
/// Edits the mutable fields of a bird's record. Deliberately excludes MetalRing (the row's
/// identity) and ColourRingCode (the ring's alphanumeric code) — this command corrects
/// biological/observational data, not the ring's code identity. ColourRingColour is included:
/// a misrecorded ring colour is a data-entry correction, same as any other field here.
/// </summary>
public sealed record UpdateBirdCommand(
    string MetalRing,
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    string? ColourRingColour,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc) : IRequest<AdminBirdDto>, ISelfAudited;
