namespace Api.Endpoints;

public sealed record UpdateSpotlogRequest(
    DateTime Ts,
    DateTime? SubmissionTs,
    decimal Latitude,
    decimal Longitude,
    string? Email,
    string? GridRef,
    string? PlaceName,
    string? Age,
    string? Notes,
    bool IsAlive);
