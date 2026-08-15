namespace Application.Features.News;

using MediatR;

public sealed record UploadNewsEmbedCommand(byte[] Content) : IRequest<UploadNewsEmbedResult>;

/// <summary>Url is a relative path ("/embeds/{name}") — served as sandboxed HTML.</summary>
public sealed record UploadNewsEmbedResult(string Url);
