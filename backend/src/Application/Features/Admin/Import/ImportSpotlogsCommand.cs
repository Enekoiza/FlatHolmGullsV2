namespace Application.Features.Admin.Import;

using MediatR;

public sealed record ImportSpotlogsCommand(
    string FileName,
    byte[] Content,
    IReadOnlyDictionary<string, string> Mapping) : IRequest<ImportSpotlogsResponse>;

public sealed record ImportSpotlogsResponse(
    int Inserted,
    int Skipped,
    IReadOnlyList<ImportRowError> Errors);
