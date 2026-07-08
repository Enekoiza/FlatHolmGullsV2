namespace Domain.Entities;

public sealed class AuditLog
{
    public int AuditId { get; set; }

    public string? Message { get; set; }

    public DateTime Ts { get; set; }

    public string? Type { get; set; }

    public string? Class { get; set; }

    public string? Method { get; set; }
}
