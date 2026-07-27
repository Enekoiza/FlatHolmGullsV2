namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using MediatR;

/// <summary>
/// Edits the mutable fields of a bird's record. Deliberately excludes MetalRing (the row's
/// identity) and ColourRingCode/ColourRingColour (the ring itself) — this command corrects
/// biological/observational data, not the ring identity.
/// </summary>
public sealed record UpdateBirdCommand(
    string MetalRing,
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc) : IRequest<AdminBirdDto>, ISelfAudited;
