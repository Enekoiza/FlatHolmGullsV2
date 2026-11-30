namespace Application.Features.Birds.Export;

using System.Globalization;

public static class BirdExcelLayout
{
    public static readonly IReadOnlyList<string> Headers =
    [
        "Record_Type", "Ring", "Specie", "Sex", "Date", "Location",
        "Latitude", "Longitude", "Age", "Status", "Colour_Ring", "Colour_Ring_Position",
    ];

    public static (IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows) Build(
        BirdExportModel model) =>
        (Headers, Rows(model));

    /// <summary>One sheet for several birds: each one's rows in turn, under a single header.</summary>
    public static (IReadOnlyList<string> Headers, IReadOnlyList<IReadOnlyList<string>> Rows) Build(
        IReadOnlyList<BirdExportModel> models) =>
        (Headers, models.SelectMany(Rows).ToList());

    private static List<IReadOnlyList<string>> Rows(BirdExportModel model)
    {
        var rows = new List<IReadOnlyList<string>>
        {
            new[]
            {
                "N",
                model.DisplayRing,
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
                model.DisplayRing,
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

        return rows;
    }

    private static string Text(string? value) => value ?? string.Empty;

    private static string Number(decimal? value) =>
        value?.ToString(CultureInfo.InvariantCulture) ?? string.Empty;

    private static string Status(bool alive) => alive ? "Alive" : "Dead";
}
