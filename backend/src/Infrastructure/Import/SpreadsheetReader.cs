namespace Infrastructure.Import;

using System.Text;
using Application.Abstractions;
using Application.Common.Exceptions;
using ClosedXML.Excel;
using Shared.Errors;

public sealed class SpreadsheetReader : ISpreadsheetReader
{
    private const string InvalidExcelMessage =
        "The Excel file is invalid. Open it in Excel, save a new copy as .xlsx and try again.";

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
                InvalidExcelMessage,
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
    // Broken relationships, which are the file's fault, are handled in OpenWorkbook.
    //
    // IOException is defensive and, as of ClosedXML 0.105.1, unverified: no corrupt payload shape
    // tried (random bytes, a hand-crafted truncated ZIP, an empty array, a real .xlsx truncated at
    // several points) actually reaches it. System.IO.Packaging.ZipPackage translates the underlying
    // InvalidDataException into FileFormatException before it escapes new XLWorkbook(stream), so
    // truncated archives land on the FormatException arm; a real .xlsx with corrupted bytes
    // mid-stream lands on InvalidDataException. The arm is kept because everything inside
    // ReadExcelCore reads from a MemoryStream over an already-buffered byte[] — there is no disk or
    // network I/O in scope, so any IOException that did arise here could only be a malformed
    // payload, never an infrastructure fault. That reasoning is load-bearing: if content ever stops
    // being a pre-buffered byte[] and this reads from a file or network stream, BadHttpRequestException
    // and ConnectionResetException (both IOException subclasses) would start being reported as 400s,
    // and this arm must be removed.
    //
    // ArgumentException is included but narrowed to exclude its two subclasses:
    // ArgumentNullException/ArgumentOutOfRangeException. ClosedXML throws plain ArgumentException
    // on some malformed part references (a genuine parse failure), but
    // ArgumentNullException/ArgumentOutOfRangeException are how this class's own positional
    // Cell(i) extraction loops would most plausibly fail on a real bug — those must stay 500s,
    // not silently become "the admin's file is bad."
    //
    // NotSupportedException was deliberately removed: no path inside ReadExcelCore throws it
    // intentionally (the unsupported-extension case throws BadRequestException from Read, which
    // runs before ReadExcel/ReadExcelCore and is outside this try entirely), so any
    // NotSupportedException that reaches this filter is exactly the class of BCL/ClosedXML
    // surprise that GlobalExceptionHandler's earlier removal of the same type was meant to
    // surface as a 500, not hide as a 400.
    //
    // Accepted tradeoff: the try in ReadExcel (wrapping ReadExcelCore) spans more than just
    // `new XLWorkbook(stream)` — it also wraps this class's own header/row extraction code (the
    // Cell(i) loops, CellText). ClosedXML materialises lazily enough that scoping the try to just
    // the constructor call would not reliably keep corrupt-file failures inside it, so this is a
    // deliberate choice: a genuine bug in the extraction loops that happens to surface as one of
    // the matched exception types will be reported to the admin as
    // `InvalidExcelMessage` instead of a 500. The narrowed exception-type matching above (rather
    // than a blanket catch) is what keeps that blast radius small.
    private static bool IsSpreadsheetParseFailure(Exception ex) =>
        ex is FormatException or InvalidDataException or System.Xml.XmlException or IOException
        || (ex is ArgumentException and not (ArgumentNullException or ArgumentOutOfRangeException))
        || IsFromNamespace(ex, "DocumentFormat.OpenXml")
        || IsFromNamespace(ex, "ClosedXML");

    // Anchored on a trailing dot so "DocumentFormat.OpenXmlFoo" — a different package that merely
    // starts with the same characters — can't be mistaken for one of ours.
    private static bool IsFromNamespace(Exception ex, string rootNamespace)
    {
        var ns = ex.GetType().Namespace;
        return ns == rootNamespace
            || ns?.StartsWith(rootNamespace + ".", StringComparison.Ordinal) == true;
    }

    // A relationship pointing at a part the package does not contain surfaces as a plain
    // InvalidOperationException; a relationship id the rels do not define surfaces as
    // ArgumentOutOfRangeException (sheet, image) or KeyNotFoundException (hyperlink). All three are
    // only translated here, around the constructor, so the same types raised by the extraction
    // loops below still count as our bug.
    private static XLWorkbook OpenWorkbook(Stream stream)
    {
        try
        {
            return new XLWorkbook(stream);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentOutOfRangeException or KeyNotFoundException)
        {
            throw new BadRequestException(ErrorCodes.BadRequest, InvalidExcelMessage, ex);
        }
    }

    private static SpreadsheetData ReadExcelCore(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = OpenWorkbook(stream);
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
