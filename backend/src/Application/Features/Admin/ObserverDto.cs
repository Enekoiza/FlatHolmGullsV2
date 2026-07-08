namespace Application.Features.Admin;

public sealed record ObserverDto(
    string? Name,
    string? Email,
    int Sightings,
    string? LastSubmittedDisplay);
