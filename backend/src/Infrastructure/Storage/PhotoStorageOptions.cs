namespace Infrastructure.Storage;

public sealed class PhotoStorageOptions
{
    public const string SectionName = "PhotoStorage";

    public string RootPath { get; set; } = string.Empty;
}
