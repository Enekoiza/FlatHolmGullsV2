namespace Application.Abstractions;

public sealed class PhotoUploadOptions
{
    public const string SectionName = "Upload";

    public string[] AllowedContentTypes { get; set; } = ["image/jpeg", "image/png", "image/webp"];

    public long MaxFileSizeBytes { get; set; } = 5 * 1024 * 1024;

    public int MaxFileCount { get; set; } = 5;

    /// <summary>Combined size of every photo in one batch submission.</summary>
    public long MaxBatchSizeBytes { get; set; } = 100 * 1024 * 1024;

    public bool RequireAtLeastOne { get; set; } = true;
}
