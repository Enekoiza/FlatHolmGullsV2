namespace Domain.Entities;

public sealed class RingColour
{
    public required string Name { get; set; }

    public bool Enabled { get; set; }

    public int SortOrder { get; set; }
}
