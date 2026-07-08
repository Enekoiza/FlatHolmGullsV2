namespace Application.Features.Admin;

using MediatR;

public sealed record DeleteObserverCommand(string Email) : IRequest;
