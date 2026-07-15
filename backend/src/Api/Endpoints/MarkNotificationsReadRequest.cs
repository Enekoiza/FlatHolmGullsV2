namespace Api.Endpoints;

/// <summary>Ids to mark as read. Omit or leave empty to mark every pending notification.</summary>
public sealed record MarkNotificationsReadRequest(IReadOnlyList<int>? Ids);
