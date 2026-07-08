namespace Application.Abstractions;

public sealed record AuditEntry(string Message, string Type, string Class, string Method);
