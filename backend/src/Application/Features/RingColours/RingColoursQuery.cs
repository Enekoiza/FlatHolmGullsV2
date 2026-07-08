namespace Application.Features.RingColours;

using MediatR;

public sealed record RingColoursQuery : IRequest<IReadOnlyList<RingColourDto>>;
