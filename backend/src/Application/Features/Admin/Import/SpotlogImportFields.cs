namespace Application.Features.Admin.Import;

public static class SpotlogImportFields
{
    public const string ColourRingCode = "colourRingCode";
    public const string RingColour = "ringColour";
    public const string Ts = "ts";
    public const string Latitude = "latitude";
    public const string Longitude = "longitude";
    public const string IsAlive = "isAlive";
    public const string Email = "email";
    public const string Age = "age";
    public const string Notes = "notes";

    public static readonly IReadOnlyList<ImportFieldDefinition> All =
    [
        new(ColourRingCode, "Colour ring code", true, ["colour_ring_code", "colourringcode", "ring_code"]),
        new(RingColour, "Colour ring colour", true, ["ring_colour", "ringcolour", "colour", "color"]),
        new(Ts, "Sighting date", true, ["ts", "date", "sighting_date"]),
        new(Latitude, "Latitude", true, ["latitude", "lat"]),
        new(Longitude, "Longitude", true, ["longitude", "lon", "long"]),
        new(IsAlive, "Status (alive/dead)", true, ["is_alive", "isalive", "status", "alive"]),
        new(Email, "Email", false, ["email"]),
        new(Age, "Age", false, ["age"]),
        new(Notes, "Notes", false, ["notes"]),
    ];
}
