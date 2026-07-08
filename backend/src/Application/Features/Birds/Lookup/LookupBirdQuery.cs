namespace Application.Features.Birds.Lookup;

using MediatR;

public sealed record LookupBirdQuery(string? MetalRing, string? ColourRingCode) : IRequest<BirdLookupResponse>;
