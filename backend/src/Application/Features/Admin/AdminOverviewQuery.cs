namespace Application.Features.Admin;

using MediatR;

public sealed record AdminOverviewQuery : IRequest<AdminOverviewResponse>;
