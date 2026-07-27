namespace Application.Features.Visitors;

using Application.Abstractions;
using MediatR;

public sealed record RecordVisitCommand(string? Ip, bool IsMobile) : IRequest, IAuditExempt;
