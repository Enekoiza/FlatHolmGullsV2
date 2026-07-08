namespace Application.Features.Sightings.Submit;

public sealed record UploadedPhoto(string FileName, string ContentType, byte[] Content)
{
    public long Length => Content.LongLength;
}
