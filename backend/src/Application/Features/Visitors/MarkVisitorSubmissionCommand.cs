namespace Application.Features.Visitors;

using MediatR;

public sealed record MarkVisitorSubmissionCommand(
    string? Ip,
    bool IsMobile,
    bool HasPhoto,
    bool HasEmail) : IRequest;
