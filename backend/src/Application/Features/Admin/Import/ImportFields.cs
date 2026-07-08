namespace Application.Features.Admin.Import;

public sealed record ImportFieldDefinition(
    string Key,
    string Label,
    bool Required,
    IReadOnlyList<string> AutoDetect);

public static class ImportFields
{
    public const string MetalRing = "metalRing";
    public const string Date = "date";
    public const string Age = "age";
    public const string Species = "species";
    public const string LeftColourRing = "leftColourRing";
    public const string RightColourRing = "rightColourRing";

    public static readonly IReadOnlyList<ImportFieldDefinition> All =
    [
        new(MetalRing, "Metal ring", true, ["ring_no"]),
        new(Date, "Visit date", true, ["visit_date"]),
        new(Age, "Age", false, ["age"]),
        new(Species, "Species", false, ["specie", "species"]),
        new(LeftColourRing, "Colour ring — left leg", false, ["lef_leg_below", "left_leg_below"]),
        new(RightColourRing, "Colour ring — right leg", false, ["right_leg_below"]),
    ];

    public static string? Detect(ImportFieldDefinition field, IReadOnlyList<string> headers)
    {
        foreach (var candidate in field.AutoDetect)
        {
            var match = headers.FirstOrDefault(h => string.Equals(h, candidate, StringComparison.OrdinalIgnoreCase));
            if (match is not null)
            {
                return match;
            }
        }

        return null;
    }
}
