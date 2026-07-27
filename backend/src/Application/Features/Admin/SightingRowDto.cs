namespace Application.Features.Admin;

public sealed record SightingRowDto(
    int SpotId,
    string? Ring,
    string? Species,
    string DateDisplay,
    string SortKey,
    decimal Latitude,
    decimal Longitude,
    string? PlaceName,
    string? Observer,
    string? ObserverEmail,
    string? MetalRing,
    string? ColourRingCode,
    string? Notes);
