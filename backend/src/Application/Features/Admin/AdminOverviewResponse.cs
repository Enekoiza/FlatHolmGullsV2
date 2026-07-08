namespace Application.Features.Admin;

public sealed record AdminOverviewResponse(
    int RingedGulls,
    int TotalSightings,
    int Observers,
    int DistinctVisitorsLastWeek,
    IReadOnlyList<RecentSightingDto> Recent);
