namespace Application.Features.Statistics;

using MediatR;

public sealed record StatisticsQuery : IRequest<StatisticsResponse>;
