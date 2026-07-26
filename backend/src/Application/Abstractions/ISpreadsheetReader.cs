namespace Application.Abstractions;

public interface ISpreadsheetReader
{
    SpreadsheetData Read(string fileName, byte[] content);
}

/// <summary>SourceRow is the 1-based line/row number in the original file (header is row 1),
/// preserved even when blank rows in between are skipped — without it, error messages report
/// the wrong row whenever the source file has any blank separator lines.</summary>
public sealed record SpreadsheetRow(int SourceRow, IReadOnlyList<string> Values);

public sealed record SpreadsheetData(
    IReadOnlyList<string> Headers,
    IReadOnlyList<SpreadsheetRow> Rows);
