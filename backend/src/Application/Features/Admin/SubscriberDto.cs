namespace Application.Features.Admin;

public sealed record SubscriberDto(
    int Id,
    string Ring,
    string MetalRing,
    string? Name,
    string Email,
    string CreatedDisplay,
    bool IsActive);
