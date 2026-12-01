namespace Domain.Entities;

public sealed class Photo
{
    public int Id { get; set; }

    public required string PhotoName { get; set; }

    public string? MetalRing { get; set; }

    public int? SpotId { get; set; }

    /// <summary>A hidden photo is not served or listed publicly, but its file and row are kept.</summary>
    public bool IsHidden { get; set; }

    /// <summary>When an administrator reviewed the photo; null until then.</summary>
    public DateTime? ReviewedAt { get; set; }

    public int ReportCount { get; set; }

    public DateTime? LastReportedAt { get; set; }
}
