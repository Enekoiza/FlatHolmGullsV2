namespace Application.Features.Admin.Spotlogs;

using MediatR;

public sealed record DeleteSpotlogCommand(int SpotId) : IRequest;
