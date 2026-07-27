namespace Application.Features.Visitors;

using Application.Abstractions;
using MediatR;

public sealed record MarkVisitorSubmissionCommand(
    string? Ip,
    bool IsMobile,
    bool HasPhoto,
    bool HasEmail) : IRequest, IAuditExempt;
