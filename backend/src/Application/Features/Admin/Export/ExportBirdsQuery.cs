namespace Application.Features.Admin.Export;

using MediatR;

public sealed record ExportBirdsQuery(DateOnly Since, ExportFormat Format) : IRequest<ExportData>;

public sealed record ExportData(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);
