namespace Application.Features.Admin.Import;

using Application.Abstractions;
using MediatR;

public sealed record ImportSpotlogsCommand(
    string FileName,
    byte[] Content,
    IReadOnlyDictionary<string, string> Mapping) : IRequest<ImportSpotlogsResponse>, IImportCommand
{
    bool IImportCommand.MayFailAfterSaving => true;
}

public sealed record ImportSpotlogsResponse(
    int Inserted,
    int Skipped,
    IReadOnlyList<ImportRowError> Errors);
