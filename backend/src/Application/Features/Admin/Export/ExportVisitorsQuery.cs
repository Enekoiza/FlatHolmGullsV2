namespace Application.Features.Admin.Export;

using MediatR;

public sealed record ExportVisitorsQuery : IRequest<ExportData>;
