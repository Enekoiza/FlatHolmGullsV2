namespace Application.Features.News;

using Application.Abstractions;
using MediatR;

public sealed class UploadNewsEmbedCommandHandler : IRequestHandler<UploadNewsEmbedCommand, UploadNewsEmbedResult>
{
    private readonly IEmbedStorage embedStorage;

    public UploadNewsEmbedCommandHandler(IEmbedStorage embedStorage)
    {
        this.embedStorage = embedStorage;
    }

    public async Task<UploadNewsEmbedResult> Handle(UploadNewsEmbedCommand request, CancellationToken cancellationToken)
    {
        var storedName = await this.embedStorage.SaveAsync(new EmbedContent(request.Content), cancellationToken);

        return new UploadNewsEmbedResult($"/embeds/{storedName}");
    }
}
