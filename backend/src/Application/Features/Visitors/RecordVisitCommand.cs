namespace Application.Features.Visitors;

using MediatR;

public sealed record RecordVisitCommand(string? Ip, bool IsMobile) : IRequest;
