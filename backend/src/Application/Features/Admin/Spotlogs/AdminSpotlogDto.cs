namespace Application.Features.Admin.Spotlogs;

using Application.Features.Birds.Lookup;

public sealed record AdminSpotlogDto(
    int SpotId,
    DateTime Ts,
    string SightedDateDisplay,
    DateTime? SubmissionTs,
    decimal Latitude,
    decimal Longitude,
    string? Email,
    string? GridRef,
    string? PlaceName,
    string? Age,
    string? Notes,
    bool IsAlive,
    int PhotoCount,
    IReadOnlyList<PhotoDto> Photos);
