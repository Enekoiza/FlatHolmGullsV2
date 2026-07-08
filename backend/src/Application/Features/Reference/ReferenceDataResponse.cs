namespace Application.Features.Reference;

public sealed record ReferenceDataResponse(
    IReadOnlyList<ReferenceOption> Statuses,
    IReadOnlyList<ReferenceOption> Species,
    IReadOnlyList<ReferenceOption> RingColours);
