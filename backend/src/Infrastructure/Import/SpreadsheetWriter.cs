namespace Infrastructure.Import;

using Application.Abstractions;
using ClosedXML.Excel;

public sealed class SpreadsheetWriter : ISpreadsheetWriter
{
    public Stream WriteXlsx(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows,
        string sheetName)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet(sheetName);

        for (var c = 0; c < headers.Count; c++)
        {
            worksheet.Cell(1, c + 1).Value = headers[c];
        }

        worksheet.Row(1).Style.Font.Bold = true;

        for (var r = 0; r < rows.Count; r++)
        {
            var row = rows[r];
            for (var c = 0; c < row.Count; c++)
            {
                worksheet.Cell(r + 2, c + 1).Value = row[c];
            }
        }

        // Columns().AdjustToContents() measures every cell in every column — on a full bird
        // export (thousands of birds plus one row per sighting) that is tens of thousands of
        // cell measurements for a cosmetic column width. Passing the (firstRow, lastRow) range
        // restricts the measurement to the header row alone, which is nearly free and the
        // columns are still readable.
        worksheet.Columns().AdjustToContents(1, 1);

        // Not disposed here — ownership passes to the caller (Results.File disposes it once the
        // response has been sent). Rewound so the caller reads from the start.
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }
}
