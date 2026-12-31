namespace Application.Features.Admin.Import;

using Application.Abstractions;
using MediatR;

public sealed record ImportBirdsCommand(
    string FileName,
    byte[] Content,
    IReadOnlyDictionary<string, string> Mapping) : IRequest<ImportBirdsResponse>, IImportCommand;

public sealed record ImportRowError(int Row, string Message);

public sealed record ImportBirdsResponse(
    int Inserted,
    int Skipped,
    IReadOnlyList<ImportRowError> Errors);
