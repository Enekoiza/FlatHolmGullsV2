namespace Application.Features.News;

using Application.Abstractions;
using MediatR;

public sealed class UploadNewsPhotoCommandHandler : IRequestHandler<UploadNewsPhotoCommand, UploadNewsPhotoResult>
{
    private readonly IPhotoStorage photoStorage;

    public UploadNewsPhotoCommandHandler(IPhotoStorage photoStorage)
    {
        this.photoStorage = photoStorage;
    }

    public async Task<UploadNewsPhotoResult> Handle(UploadNewsPhotoCommand request, CancellationToken cancellationToken)
    {
        var storedName = await this.photoStorage.SaveAsync(
            new PhotoContent(request.FileName, request.ContentType, request.Content), cancellationToken);

        // Served by the same GET /photos/{name} route sighting photos use — the file name is a
        // timestamp+guid, so this is safe to reference directly with no DB association needed.
        return new UploadNewsPhotoResult($"/photos/{storedName}");
    }
}
