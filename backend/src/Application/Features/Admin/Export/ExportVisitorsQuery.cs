namespace Application.Features.Admin.Export;

using MediatR;

/// <summary>
/// Since is an optional escape hatch, not a normal filter: the visitor table has no retention
/// policy and only ever grows, so once it exceeds ExportVisitorsQueryHandler.MaxExportRows an
/// unfiltered export is permanently blocked. Passing a date lets an admin still get a (partial)
/// export instead of being stuck forever.
/// </summary>
public sealed record ExportVisitorsQuery(ExportFormat Format, DateOnly? Since = null) : IRequest<ExportData>;
