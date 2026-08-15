namespace Domain.Entities;

public sealed class NewsItem
{
    public int Id { get; set; }

    public required string Title { get; set; }

    public required string Body { get; set; }

    public DateTime CreatedTs { get; set; }
}
