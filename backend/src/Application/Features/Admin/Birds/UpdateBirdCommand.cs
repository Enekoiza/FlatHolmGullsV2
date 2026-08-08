namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using MediatR;

/// <summary>
/// Edits the mutable fields of a bird's record. Deliberately excludes MetalRing (the row's
/// identity) — every relationship (spotlog, subscriptions) links on it, so it can never change
/// here. ColourRingCode and ColourRingColour are both included: a misrecorded ring code or
/// colour is a data-entry correction, same as any other field here. Changing ColourRingCode
/// does not affect this bird's existing sightings (they link by MetalRing), but any future
/// public submission or shared link using the old code will no longer find it — the frontend
/// requires the admin to explicitly confirm a colour-ring-code change before calling this.
/// </summary>
public sealed record UpdateBirdCommand(
    string MetalRing,
    string? Sex,
    string? Specie,
    bool Alive,
    string? Age,
    string? ColourRingPosition,
    string? ColourRingCode,
    string? ColourRingColour,
    decimal? Latitude,
    decimal? Longitude,
    string? GridRef,
    string? PlaceName,
    DateTime? RingedDateUtc) : IRequest<AdminBirdDto>, ISelfAudited;
