namespace Application.Features.Photos;

using Application.Abstractions;
using MediatR;

/// <summary>An anonymous report that a photo is inappropriate; audit-exempt like other public commands.</summary>
public sealed record ReportPhotoCommand(int PhotoId) : IRequest, IAuditExempt;
