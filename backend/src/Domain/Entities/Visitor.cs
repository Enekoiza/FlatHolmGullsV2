namespace Domain.Entities;

public sealed class Visitor
{
    public int Id { get; set; }

    public string? Ip { get; set; }

    public string? Country { get; set; }

    public string? City { get; set; }

    public DateTime Ts { get; set; }

    public bool IsMobile { get; set; }

    public bool IsDataSubmitted { get; set; }

    public bool IsPhotoSubmitted { get; set; }

    public bool IsEmailSubmitted { get; set; }
}
