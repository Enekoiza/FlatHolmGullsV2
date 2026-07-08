namespace Application.Abstractions;

public sealed class PhotoUploadOptions
{
    public const string SectionName = "Upload";

    public string[] AllowedContentTypes { get; set; } = ["image/jpeg", "image/png", "image/webp"];

    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    public int MaxFileCount { get; set; } = 5;

    public bool RequireAtLeastOne { get; set; } = true;
}
