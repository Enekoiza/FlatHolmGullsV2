namespace Application.Abstractions;

public sealed record StoredPhoto(Stream Content, string ContentType, string FileName);
