namespace Infrastructure.Import;

using System.Text;
using Application.Abstractions;
using Application.Common.Exceptions;
using ClosedXML.Excel;
using Shared.Errors;

public sealed class SpreadsheetReader : ISpreadsheetReader
{
    public SpreadsheetData Read(string fileName, byte[] content)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".csv" => ReadCsv(content),
            ".xlsx" or ".xlsm" => ReadExcel(content),
            _ => throw new BadRequestException(ErrorCodes.BadRequest, "Only .csv and .xlsx files are supported."),
        };
    }

    private static SpreadsheetData ReadExcel(byte[] content)
    {
        try
        {
            return ReadExcelCore(content);
        }
        catch (Exception ex) when (IsSpreadsheetParseFailure(ex))
        {
            throw new BadRequestException(
                ErrorCodes.BadRequest,
                "That file could not be read as a spreadsheet.",
                ex);
        }
    }

    // ClosedXML/OpenXML surface an unreadable workbook through several unrelated types depending
    // on how far the parse got: a non-ZIP payload (random bytes, a renamed .xls, or a
    // password-encrypted workbook, which is an OLE compound file) fails inside
    // System.IO.Packaging as FileFormatException (a FormatException, *not* an
    // InvalidDataException, so GlobalExceptionHandler's existing 400 map never sees it); a
    // damaged ZIP entry surfaces as InvalidDataException; a well-formed package with broken
    // sheet XML surfaces as XmlException, OpenXmlPackageException or one of ClosedXML's own
    // parse exceptions. All of those are "the admin uploaded a file we can't read", i.e. a 400.
    // Matching the OpenXML/ClosedXML ones by namespace avoids taking a compile-time dependency
    // on a transitive package's exception types. Everything else (NullReference,
    // InvalidOperation, OperationCanceled, OutOfMemory) stays a 500 on purpose — that's a real
    // bug, not a client mistake — as does the BadRequestException ReadExcelCore throws itself.
    private static bool IsSpreadsheetParseFailure(Exception ex) =>
        ex is FormatException or InvalidDataException or System.Xml.XmlException or NotSupportedException
        || ex.GetType().Namespace?.StartsWith("DocumentFormat.OpenXml", StringComparison.Ordinal) == true
        || ex.GetType().Namespace?.StartsWith("ClosedXML", StringComparison.Ordinal) == true;

    private static SpreadsheetData ReadExcelCore(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new BadRequestException(ErrorCodes.BadRequest, "The workbook has no worksheets.");

        var range = worksheet.RangeUsed();
        if (range is null)
        {
            return new([], []);
        }

        var rows = range.RowsUsed().ToList();
        if (rows.Count == 0)
        {
            return new([], []);
        }

        var columnCount = range.ColumnCount();

        // Read the header row positionally (Cell(i), same as the data rows below), not via
        // Cells() — which silently skips empty cells. A single blank header cell anywhere would
        // otherwise shift every header after it one column left of the data it actually maps to.
        var headers = new List<string>(columnCount);
        var headerRow = rows[0];
        for (var i = 1; i <= columnCount; i++)
        {
            headers.Add(headerRow.Cell(i).GetString().Trim());
        }

        var dataRows = new List<SpreadsheetRow>();
        foreach (var row in rows.Skip(1))
        {
            var values = new List<string>(headers.Count);
            for (var i = 1; i <= headers.Count; i++)
            {
                values.Add(CellText(row.Cell(i)));
            }

            dataRows.Add(new SpreadsheetRow(row.RowNumber(), values));
        }

        return new(headers, dataRows);
    }

    private static string CellText(IXLCell cell)
    {
        // A date-typed cell's GetString() returns its display-formatted text, which depends on
        // the workbook's locale/number format and rarely matches any of the fixed formats the
        // importer parses. Reading the underlying DateTime and re-emitting it as ISO 8601 avoids
        // that mismatch entirely.
        if (cell.DataType == XLDataType.DateTime && cell.TryGetValue(out DateTime dateValue))
        {
            return dateValue.ToString("yyyy-MM-dd");
        }

        return cell.GetString().Trim();
    }

    private static SpreadsheetData ReadCsv(byte[] content)
    {
        var text = DecodeText(content);

        var records = ParseCsv(text);
        if (records.Count == 0)
        {
            return new([], []);
        }

        var headers = records[0].Select(h => h.Trim()).ToList();
        var dataRows = new List<SpreadsheetRow>();
        for (var lineIndex = 1; lineIndex < records.Count; lineIndex++)
        {
            var record = records[lineIndex];
            if (record.All(string.IsNullOrWhiteSpace))
            {
                // Skip blank separator lines but keep the 1-based source line number (lineIndex
                // + 1) accurate for every row after it — otherwise error messages report the
                // wrong line for any file with blank rows in the middle.
                continue;
            }

            var values = new List<string>(headers.Count);
            for (var i = 0; i < headers.Count; i++)
            {
                values.Add(i < record.Count ? record[i].Trim() : string.Empty);
            }

            dataRows.Add(new SpreadsheetRow(lineIndex + 1, values));
        }

        return new(headers, dataRows);
    }

    private static string DecodeText(byte[] content)
    {
        // Excel's plain "CSV (Comma delimited)" export on Windows writes the system codepage
        // (Windows-1252 in the UK), not UTF-8 — only "CSV UTF-8" adds a BOM. Sniff the BOM first
        // and only fall back to a strict UTF-8 decode (which throws on invalid bytes) then
        // Latin-1 (a close approximation of Windows-1252 without adding a codepage-provider
        // dependency), rather than silently decoding everything as UTF-8 and turning accented
        // characters into U+FFFD replacement characters.
        if (content.Length >= 3 && content[0] == 0xEF && content[1] == 0xBB && content[2] == 0xBF)
        {
            return new UTF8Encoding(false).GetString(content, 3, content.Length - 3);
        }

        if (content.Length >= 2 && content[0] == 0xFF && content[1] == 0xFE)
        {
            return Encoding.Unicode.GetString(content, 2, content.Length - 2);
        }

        if (content.Length >= 2 && content[0] == 0xFE && content[1] == 0xFF)
        {
            return Encoding.BigEndianUnicode.GetString(content, 2, content.Length - 2);
        }

        try
        {
            return new UTF8Encoding(false, throwOnInvalidBytes: true).GetString(content);
        }
        catch (DecoderFallbackException)
        {
            return Encoding.Latin1.GetString(content);
        }
    }

    private static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var field = new StringBuilder();
        var current = new List<string>();
        var inQuotes = false;

        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];

            if (inQuotes)
            {
                if (c == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"')
                    {
                        field.Append('"');
                        i++;
                    }
                    else
                    {
                        inQuotes = false;
                    }
                }
                else
                {
                    field.Append(c);
                }

                continue;
            }

            switch (c)
            {
                case '"':
                    inQuotes = true;
                    break;
                case ',':
                    current.Add(field.ToString());
                    field.Clear();
                    break;
                case '\r':
                    break;
                case '\n':
                    current.Add(field.ToString());
                    field.Clear();
                    rows.Add(current);
                    current = [];
                    break;
                default:
                    field.Append(c);
                    break;
            }
        }

        if (field.Length > 0 || current.Count > 0)
        {
            current.Add(field.ToString());
            rows.Add(current);
        }

        return rows;
    }
}
