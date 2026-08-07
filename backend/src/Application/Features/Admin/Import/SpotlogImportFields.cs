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
    public const string ObserverName = "observerName";
    public const string Age = "age";
    public const string Notes = "notes";

    public static readonly IReadOnlyList<ImportFieldDefinition> All =
    [
        new(ColourRingCode, "Colour Ring Code", true, ["Colour Ring Code", "colour_ring_code", "colourringcode", "ring_code"]),
        new(RingColour, "Colour Ring Colour", true, ["Colour Ring Colour", "ring_colour", "ringcolour", "colour", "color"]),
        new(Ts, "Sighting Date", true, ["Sighting Date", "ts", "date", "sighting_date"]),
        new(Latitude, "Latitude", true, ["Latitude", "latitude", "lat"]),
        new(Longitude, "Longitude", true, ["Longitude", "longitude", "lon", "long"]),
        new(IsAlive, "Is Alive", true, ["Is Alive", "is_alive", "isalive", "status", "alive"]),
        new(Email, "Email", false, ["Email", "email"]),
        new(ObserverName, "Name", false, ["Name", "name", "observer_name", "observername", "observer"]),
        new(Age, "Age", false, ["Age", "age"]),
        new(Notes, "Notes", false, ["Notes", "notes"]),
    ];
}
