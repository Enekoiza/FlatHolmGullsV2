namespace Application.Features.Admin;

using MediatR;

public sealed record SetSubscriberActiveCommand(int Id, bool IsActive) : IRequest;
