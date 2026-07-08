namespace Application.Features.Admin;

using MediatR;

public sealed record VisitorsQuery : IRequest<VisitorsResponse>;

public sealed record VisitorsResponse(int Total, IReadOnlyList<VisitorDto> Visitors);
