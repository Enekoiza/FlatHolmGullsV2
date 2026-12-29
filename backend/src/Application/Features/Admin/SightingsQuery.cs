namespace Application.Features.Admin;

using MediatR;

public sealed record SightingsQuery(int Page = 1, int PageSize = 200, string? UserId = null) : IRequest<SightingsPageDto>;
