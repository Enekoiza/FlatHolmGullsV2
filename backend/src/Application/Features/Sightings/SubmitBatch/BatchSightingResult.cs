namespace Application.Features.Sightings.SubmitBatch;

/// <summary>
/// The outcome for one gull: the saved sighting, or the code and message explaining why it was
/// not saved (with per-field errors when the details failed validation).
/// </summary>
public sealed record BatchSightingResult(
    int Index,
    bool Saved,
    int? SpotId = null,
    string? PublicId = null,
    string? Code = null,
    string? Message = null,
    IReadOnlyDictionary<string, string[]>? Errors = null);
