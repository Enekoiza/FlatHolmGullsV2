namespace Domain.Enums;

using System;

public static class GullSpeciesNames
{
    public const string LesserBlackBackedGull = "Lesser Black-backed Gull";

    public const string HerringGull = "Herring Gull";

    public static string ToDisplayName(GullSpecies species) => species switch
    {
        GullSpecies.LesserBlackBackedGull => LesserBlackBackedGull,
        GullSpecies.HerringGull => HerringGull,
        _ => throw new ArgumentOutOfRangeException(nameof(species), species, "Unknown gull species."),
    };
}
