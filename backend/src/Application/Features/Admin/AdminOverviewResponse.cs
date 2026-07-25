namespace Application.Features.Admin;

public sealed record AdminOverviewResponse(
    int RingedGulls,
    int TotalSightings,
    int Observers,
    int DistinctVisitorsLastWeek,
    int SightingsLast30Days,
    IReadOnlyList<RecentSightingDto> Recent);
