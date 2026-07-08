namespace Application.Abstractions;

public interface ISpreadsheetReader
{
    SpreadsheetData Read(string fileName, byte[] content);
}

public sealed record SpreadsheetData(
    IReadOnlyList<string> Headers,
    IReadOnlyList<IReadOnlyList<string>> Rows);
