namespace Application.Features.Admin.Import;

using Application.Abstractions;
using MediatR;

public sealed record ImportPreviewCommand(string FileName, byte[] Content) : IRequest<ImportPreviewResponse>, IImportCommand;

public sealed record ImportFieldMapping(
    string Key,
    string Label,
    bool Required,
    string? DetectedColumn,
    IReadOnlyList<string> ExpectedColumns);

public sealed record ImportPreviewResponse(
    IReadOnlyList<string> Columns,
    int RowCount,
    IReadOnlyList<IReadOnlyList<string>> SampleRows,
    IReadOnlyList<ImportFieldMapping> Fields);
