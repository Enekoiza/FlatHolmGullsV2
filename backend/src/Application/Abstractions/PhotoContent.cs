namespace Application.Abstractions;

public sealed record PhotoContent(string OriginalFileName, string ContentType, byte[] Content);
