namespace Application.Features.Admin.Import;

using Application.Abstractions;
using MediatR;

public sealed record ImportSpotlogsPreviewCommand(string FileName, byte[] Content) : IRequest<ImportPreviewResponse>, IImportCommand;
