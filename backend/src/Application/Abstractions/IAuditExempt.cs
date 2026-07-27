namespace Application.Abstractions;

/// <summary>
/// Marks a command as too high-frequency or too low-value to audit. Implemented by anonymous,
/// fire-every-page-view commands (e.g. <c>RecordVisitCommand</c>) where an audit row would only
/// record "Handled X" with no user or payload, at the cost of a second DbContext and an insert
/// on the busiest anonymous endpoint, and would grow the audit log without bound.
/// </summary>
public interface IAuditExempt;
