namespace Application.Features.Admin;

public sealed record SightingsPageDto(IReadOnlyList<SightingRowDto> Items, int TotalCount, int Page, int PageSize);
