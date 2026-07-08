namespace Infrastructure.Import;

using System.Text;
using Application.Abstractions;
using ClosedXML.Excel;

public sealed class SpreadsheetReader : ISpreadsheetReader
{
    public SpreadsheetData Read(string fileName, byte[] content)
    {
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension switch
        {
            ".csv" => ReadCsv(content),
            ".xlsx" or ".xlsm" => ReadExcel(content),
            _ => throw new NotSupportedException("Only .csv and .xlsx files are supported."),
        };
    }

    private static SpreadsheetData ReadExcel(byte[] content)
    {
        using var stream = new MemoryStream(content);
        using var workbook = new XLWorkbook(stream);
        var worksheet = workbook.Worksheets.FirstOrDefault()
            ?? throw new InvalidOperationException("The workbook has no worksheets.");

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

        var headers = rows[0].Cells().Select(c => c.GetString().Trim()).ToList();

        var dataRows = new List<IReadOnlyList<string>>();
        foreach (var row in rows.Skip(1))
        {
            var values = new List<string>(headers.Count);
            for (var i = 1; i <= headers.Count; i++)
            {
                values.Add(row.Cell(i).GetString().Trim());
            }

            dataRows.Add(values);
        }

        return new(headers, dataRows);
    }

    private static SpreadsheetData ReadCsv(byte[] content)
    {
        var text = new UTF8Encoding(false).GetString(content);
        if (text.Length > 0 && text[0] == '﻿')
        {
            text = text[1..];
        }

        var records = ParseCsv(text);
        if (records.Count == 0)
        {
            return new([], []);
        }

        var headers = records[0].Select(h => h.Trim()).ToList();
        var dataRows = new List<IReadOnlyList<string>>();
        foreach (var record in records.Skip(1))
        {
            var values = new List<string>(headers.Count);
            for (var i = 0; i < headers.Count; i++)
            {
                values.Add(i < record.Count ? record[i].Trim() : string.Empty);
            }

            dataRows.Add(values);
        }

        return new(headers, dataRows);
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

        return rows.Where(r => r.Any(cell => !string.IsNullOrWhiteSpace(cell))).ToList();
    }
}
