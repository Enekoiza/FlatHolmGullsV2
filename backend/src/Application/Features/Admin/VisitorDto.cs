namespace Application.Features.Admin;

public sealed record VisitorDto(
    int Id,
    string? Ip,
    string? Country,
    string? City,
    string DateDisplay,
    string SortKey,
    bool IsMobile,
    bool IsDataSubmitted,
    bool IsPhotoSubmitted,
    bool IsEmailSubmitted);
