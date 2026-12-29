namespace Domain.Entities;

public sealed class UserProfile
{
    public required string UserId { get; set; }

    public required string FirstName { get; set; }

    public required string Surname { get; set; }

    public DateTime RegisteredTs { get; set; }

    public DateTime? LastLoginTs { get; set; }

    public DateTime? BannedTs { get; set; }

    public string? BanReason { get; set; }

    public string FullName => $"{FirstName} {Surname}";
}
