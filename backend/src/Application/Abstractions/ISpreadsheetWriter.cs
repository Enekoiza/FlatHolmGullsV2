namespace Application.Abstractions;

public interface ISpreadsheetWriter
{
    // A caller-owned, already-rewound Stream — not byte[] — so a large export (thousands of
    // birds/spotlogs) doesn't pay for a second full-size copy via ToArray() on top of the
    // MemoryStream ClosedXML already wrote into. Results.File accepts a Stream directly and
    // disposes it once the response has been sent.
    Stream WriteXlsx(
        IReadOnlyList<string> headers,
        IReadOnlyList<IReadOnlyList<string>> rows,
        string sheetName);
}
