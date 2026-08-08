namespace Application.Abstractions;

public sealed class AppOptions
{
    public const string SectionName = "App";

    public string PublicUrl { get; set; } = "https://flatholmgulls.com";
}
