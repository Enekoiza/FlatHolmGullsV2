namespace Application.Features.Admin;

public sealed record RecentSightingDto(
    int SpotId,
    string DateDisplay,
    decimal Latitude,
    decimal Longitude,
    string? PlaceName,
    string? Ring,
    string? Observer,
    string? MetalRing,
    string? ColourRingCode);
