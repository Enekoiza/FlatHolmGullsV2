namespace Application.Features.Birds.Export;

using System.Globalization;

public static class BirdExcelLayout
{
    public static readonly IReadOnlyList<string> Headers =
    [
        "Record_Type", "Metal_Ring", "Specie", "Sex", "Date", "Location",
        "Latitude", "Longitude", "Age", "Status", "Colour_Ring", "Colour_Ring_Position",
    ];

    public static (IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows) Build(BirdExportModel model)
    {
        var rows = new List<IReadOnlyList<string>>
        {
            new[]
            {
                "N",
                model.MetalRing,
                Text(model.Specie),
                Text(model.Sex),
                Text(model.RingedDateDisplay),
                Text(model.PlaceName),
                Number(model.Latitude),
                Number(model.Longitude),
                Text(model.Age),
                Status(model.Alive),
                Text(model.ColourRingCode),
                Text(model.ColourRingPosition),
            },
        };

        foreach (var s in model.Sightings)
        {
            rows.Add(new[]
            {
                "S",
                model.MetalRing,
                Text(model.Specie),
                Text(model.Sex),
                Text(s.DateDisplay),
                Text(s.PlaceName),
                Number(s.Latitude),
                Number(s.Longitude),
                Text(s.Age),
                Status(s.Alive),
                Text(model.ColourRingCode),
                Text(model.ColourRingPosition),
            });
        }

        return (Headers, rows);
    }

    private static string Text(string? value) => value ?? string.Empty;

    private static string Number(decimal? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Status(bool alive) => alive ? "Alive" : "Dead";
}
