namespace Application.Features.Admin.Import;

using Application.Abstractions;
using MediatR;

public sealed class ImportSpotlogsPreviewCommandHandler : IRequestHandler<ImportSpotlogsPreviewCommand, ImportPreviewResponse>
{
    private readonly ISpreadsheetReader reader;

    public ImportSpotlogsPreviewCommandHandler(ISpreadsheetReader reader)
    {
        this.reader = reader;
    }

    public Task<ImportPreviewResponse> Handle(ImportSpotlogsPreviewCommand request, CancellationToken cancellationToken)
    {
        var data = this.reader.Read(request.FileName, request.Content);

        var fields = SpotlogImportFields.All
            .Select(f => new ImportFieldMapping(
                f.Key,
                f.Label,
                f.Required,
                ImportFields.Detect(f, data.Headers),
                f.AutoDetect))
            .ToList();

        var sample = data.Rows.Take(5).Select(r => r.Values).ToList();

        return Task.FromResult(new ImportPreviewResponse(data.Headers, data.Rows.Count, sample, fields));
    }
}
