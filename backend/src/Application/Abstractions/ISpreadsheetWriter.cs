namespace Application.Abstractions;

public interface ISpreadsheetWriter
{
    byte[] WriteXlsx(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows,
        string sheetName);
}
