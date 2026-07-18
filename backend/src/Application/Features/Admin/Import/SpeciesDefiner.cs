namespace Application.Features.Admin.Import;

using Domain.Enums;

public static class SpeciesDefiner
{
    /// <summary>
    /// Maps known species codes from imported spreadsheets to their display name.
    /// Any other value (already a full name, or unrecognised) is passed through unchanged.
    /// </summary>
    public static string GetSpecies(string value)
    {
        return value.Trim().ToUpperInvariant() switch
        {
            "HERGU" => GullSpeciesNames.HerringGull,
            "LBBGU" => GullSpeciesNames.LesserBlackBackedGull,
            _ => value,
        };
    }
}
