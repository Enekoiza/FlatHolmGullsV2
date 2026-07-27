namespace Application.Abstractions;

/// <summary>
/// Marks a command that writes its own detailed audit entry (e.g. a before/after diff) instead
/// of relying on <c>AuditBehaviour</c>'s generic "Handled X" entry — the generic entry is
/// skipped for these so the two don't both fire for the same request. Distinct from
/// <see cref="IAuditExempt"/>: that means "not worth auditing at all", this means "audited, just
/// not by the generic behaviour".
/// </summary>
public interface ISelfAudited;
