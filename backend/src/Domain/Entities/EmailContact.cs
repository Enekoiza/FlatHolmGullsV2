namespace Domain.Entities;

public sealed class EmailContact
{
    public int Id { get; set; }

    public string? Address { get; set; }

    public string? Name { get; set; }

    public bool IsActive { get; set; } = true;
}
