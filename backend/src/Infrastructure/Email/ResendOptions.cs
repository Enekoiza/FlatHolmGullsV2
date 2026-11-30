namespace Infrastructure.Email;

public sealed class ResendOptions
{
    public const string SectionName = "Resend";

    public string? ApiKey { get; set; }

    public string FromEmail { get; set; } = "onboarding@resend.dev";

    public string FromName { get; set; } = "Flat Holm Gulls";

    /// <summary>
    /// The most send attempts the email queue makes each second, so a burst of notifications does
    /// not trip Resend's rate limit. Zero or less sends without pausing.
    /// </summary>
    public double MaxEmailsPerSecond { get; set; } = 2;
}
