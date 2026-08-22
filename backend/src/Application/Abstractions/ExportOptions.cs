namespace Application.Abstractions;

/// <summary>
/// Row caps for the admin CSV/Excel exports — a safety limit, not a product feature: every export
/// handler that uses these fails loudly and cheaply (a row count, before building any row content)
/// rather than letting the process OOM on an export that was always going to fail once the table
/// grew large enough.
///
/// Xlsx gets a lower cap than CSV in both pairs below: measured against SpreadsheetWriter
/// (ClosedXML, which builds the whole workbook in memory — there's no streaming xlsx writer here),
/// 200,000 rows peaks around 483MB working set versus ~211MB at 50,000.
///
/// The visitors export additionally streams its CSV row-by-row from the database
/// (AsAsyncEnumerable, see ExportVisitorsQueryHandler) and emits 8 columns, so its CSV cap can sit
/// higher. The gull records export (ExportBirdsQueryHandler) has no equivalent streaming path —
/// it fully materializes the qualifying birds and their sightings into C# lists before either
/// format is written, on top of 15 columns rather than 8 — so both of its caps are set lower,
/// regardless of format, to bound that materialization cost rather than just the final write.
/// </summary>
public sealed class ExportOptions
{
    public const string SectionName = "Export";

    public int MaxCsvRows { get; set; } = 200_000;

    public int MaxXlsxRows { get; set; } = 50_000;

    public int MaxBirdsCsvRows { get; set; } = 100_000;

    public int MaxBirdsXlsxRows { get; set; } = 30_000;
}
