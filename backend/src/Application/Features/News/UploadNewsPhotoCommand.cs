namespace Application.Features.News;

using MediatR;

public sealed record UploadNewsPhotoCommand(string FileName, string ContentType, byte[] Content)
    : IRequest<UploadNewsPhotoResult>;

/// <summary>Url is a relative path ("/photos/{name}") — the same route sighting photos are served from.</summary>
public sealed record UploadNewsPhotoResult(string Url);
