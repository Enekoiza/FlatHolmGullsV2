namespace Infrastructure.Email;

public sealed class ResendOptions
{
    public const string SectionName = "Resend";

    public string? ApiKey { get; set; }

    public string FromEmail { get; set; } = "onboarding@resend.dev";

    public string FromName { get; set; } = "Flat Holm Gulls";
}
