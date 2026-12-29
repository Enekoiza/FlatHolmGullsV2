namespace Domain.Entities;

/// <summary>A single-use link that lets the owner of an email set the account's password.</summary>
public sealed class AccountToken
{
    public int Id { get; set; }

    public required string UserId { get; set; }

    /// <summary>SHA-256 of the token; the token itself only ever exists in the email.</summary>
    public required string TokenHash { get; set; }

    public DateTime CreatedTs { get; set; }

    public DateTime ExpiresTs { get; set; }
}
