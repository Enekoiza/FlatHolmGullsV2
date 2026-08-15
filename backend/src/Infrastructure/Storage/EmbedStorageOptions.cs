namespace Infrastructure.Storage;

public sealed class EmbedStorageOptions
{
    public const string SectionName = "EmbedStorage";

    public string RootPath { get; set; } = string.Empty;
}
