namespace Api.Endpoints;

/// <summary>One entry of the "Birds" JSON field of a batch submission.</summary>
public sealed record BatchBirdForm(
    Guid? SubmissionId,
    string? ColourRingCode,
    string? RingColour,
    string? Species,
    string? Status,
    string? Notes);
