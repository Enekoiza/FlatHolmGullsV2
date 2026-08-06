namespace Application.Features.Birds.Lookup;

public sealed record SightingDto(
    int SpotId,
    DateTime SightedDateUtc,
    string SightedDateDisplay,
    DateTime? SubmissionDateUtc,
    decimal Latitude,
    decimal Longitude,
    string Status,
    string? PlaceName,
    string? GridRef,
    string? Age);
