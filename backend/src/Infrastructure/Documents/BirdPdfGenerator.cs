namespace Infrastructure.Documents;

using System.Globalization;
using Application.Abstractions;
using Application.Features.Birds.Export;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

public sealed class BirdPdfGenerator : IBirdPdfGenerator
{
    static BirdPdfGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public byte[] Generate(BirdExportModel model)
    {
        var (badgeBg, badgeText) = BadgeColours(model.ColourRingColour);

        return Document.Create(doc =>
        {
            doc.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(40);
                page.DefaultTextStyle(t => t.FontSize(10).FontColor("#333333"));

                page.Content().Column(col =>
                {
                    col.Spacing(24);

                    col.Item().Text($"Data of {model.MetalRing}")
                        .FontSize(26).Bold().FontColor("#6366f1");

                    col.Item().Table(table =>
                    {
                        table.ColumnsDefinition(c =>
                        {
                            c.RelativeColumn();
                            c.RelativeColumn(2);
                            c.RelativeColumn();
                            c.RelativeColumn();
                            c.RelativeColumn();
                        });

                        table.Header(h =>
                        {
                            HeaderCell(h.Cell(), "Ringed Date");
                            HeaderCell(h.Cell(), "Specie");
                            HeaderCell(h.Cell(), "Metal Ring");
                            HeaderCell(h.Cell(), "Colour Ring");
                            HeaderCell(h.Cell(), "Ringed as");
                        });

                        DataCell(table.Cell(), model.RingedDateDisplay);
                        DataCell(table.Cell(), model.Specie);
                        DataCell(table.Cell(), model.MetalRing);
                        table.Cell().PaddingVertical(6).AlignCenter().AlignMiddle()
                            .Element(e => e.Background(badgeBg).PaddingVertical(4).PaddingHorizontal(10))
                            .Text(model.ColourRingCode ?? "—").FontColor(badgeText).SemiBold();
                        DataCell(table.Cell(), model.Age);
                    });

                    if (model.Sightings.Count > 0)
                    {
                        col.Item().Table(table =>
                        {
                            table.ColumnsDefinition(c =>
                            {
                                c.RelativeColumn();
                                c.RelativeColumn(2);
                                c.RelativeColumn();
                                c.RelativeColumn();
                            });

                            table.Header(h =>
                            {
                                HeaderCell(h.Cell(), "Date");
                                HeaderCell(h.Cell(), "Place name");
                                HeaderCell(h.Cell(), "Latitude");
                                HeaderCell(h.Cell(), "Longitude");
                            });

                            foreach (var s in model.Sightings)
                            {
                                DataCell(table.Cell(), s.DateDisplay);
                                DataCell(table.Cell(), s.PlaceName);
                                DataCell(table.Cell(), Number(s.Latitude));
                                DataCell(table.Cell(), Number(s.Longitude));
                            }
                        });
                    }
                });

                page.Footer().AlignCenter().Text(t =>
                {
                    t.Span("Page ");
                    t.CurrentPageNumber();
                });
            });
        }).GeneratePdf();
    }

    private static void HeaderCell(IContainer cell, string text) =>
        cell.Background("#f3f4f6").PaddingVertical(6).PaddingHorizontal(6).AlignCenter()
            .Text(text).SemiBold().FontSize(9.5f);

    private static void DataCell(IContainer cell, string? text) =>
        cell.PaddingVertical(6).PaddingHorizontal(6).AlignCenter()
            .Text(text ?? string.Empty);

    private static string Number(decimal value) => value.ToString(CultureInfo.InvariantCulture);

    private static (string Background, string Text) BadgeColours(string? colour) => colour switch
    {
        "White" => ("#e5e7eb", "#333333"),
        "Yellow" => ("#f5c518", "#333333"),
        "Orange" => ("#f28c28", "#ffffff"),
        "Red" => ("#d8452a", "#ffffff"),
        "Green" => ("#2f9e57", "#ffffff"),
        "Black" => ("#333333", "#ffffff"),
        "Blue" => ("#6366f1", "#ffffff"),
        _ => ("#6366f1", "#ffffff"),
    };
}
