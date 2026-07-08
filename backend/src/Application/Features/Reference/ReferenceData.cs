namespace Application.Features.Reference;

using Domain.Enums;

public static class ReferenceData
{
    public static ReferenceDataResponse Create() => new(
        Statuses:
        [
            new(nameof(SightingStatus.Alive), "Alive"),
            new(nameof(SightingStatus.Dead), "Dead"),
        ],
        Species:
        [
            new(nameof(GullSpecies.LesserBlackBackedGull), GullSpeciesNames.LesserBlackBackedGull),
            new(nameof(GullSpecies.HerringGull), GullSpeciesNames.HerringGull),
        ],
        RingColours: []);
}
