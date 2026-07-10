namespace Infrastructure.Identity;

public sealed class AdminSeedOptions
{
    public const string SectionName = "Admin";

    public string? UserName { get; set; }

    public string? Password { get; set; }

    public string? Email { get; set; }
}
