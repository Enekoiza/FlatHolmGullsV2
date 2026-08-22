namespace Application.Features.Health;

using MediatR;

public sealed record HealthQuery : IRequest<HealthResponse>;
