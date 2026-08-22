namespace Application.Features.Birds.Lookup;

using MediatR;

public sealed record LookupBirdQuery(
    string? MetalRing,
    string? ColourRingCode,
    string? ColourRingColour = null,
    // Resolves the bird whose public record page URL fell back to this (no colour ring code to
    // route on instead) — see BirdBto.PublicId.
    string? PublicId = null) : IRequest<BirdLookupResponse>;
