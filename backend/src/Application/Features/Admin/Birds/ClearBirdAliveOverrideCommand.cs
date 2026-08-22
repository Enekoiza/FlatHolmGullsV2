namespace Application.Features.Admin.Birds;

using Application.Abstractions;
using MediatR;

/// <summary>
/// Hands control of a bird's Alive value back to <see cref="Application.Common.SpotlogAliveReconciler"/>,
/// clearing whatever manual override an earlier <see cref="UpdateBirdCommand"/> set.
/// </summary>
public sealed record ClearBirdAliveOverrideCommand(string MetalRing) : IRequest<AdminBirdDto>, ISelfAudited;
