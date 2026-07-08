namespace Application.Features.RingColours;

using MediatR;

public sealed record UpdateRingColourCommand(string Name, bool Enabled) : IRequest;
