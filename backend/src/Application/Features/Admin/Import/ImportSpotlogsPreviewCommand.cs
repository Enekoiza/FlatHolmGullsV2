namespace Application.Features.Admin.Import;

using MediatR;

public sealed record ImportSpotlogsPreviewCommand(string FileName, byte[] Content) : IRequest<ImportPreviewResponse>;
