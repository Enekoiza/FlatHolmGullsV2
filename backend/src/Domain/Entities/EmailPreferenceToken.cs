namespace Domain.Entities;

public sealed class EmailPreferenceToken
{
    public int Id { get; set; }

    public required string Email { get; set; }

    public required string Token { get; set; }

    public DateTime CreatedTs { get; set; }
}
