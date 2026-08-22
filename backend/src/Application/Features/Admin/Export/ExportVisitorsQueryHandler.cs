namespace Application.Features.Admin.Export;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class ExportVisitorsQueryHandler : IRequestHandler<ExportVisitorsQuery, ExportData>
{
    private static readonly string[] Headers =
    [
        "IP", "Country", "City", "When", "Mobile", "Data submitted", "Photo submitted", "Email submitted",
    ];

    // Visitor has no retention policy — every page view is recorded and never pruned, so unlike
    // ExportBirdsQueryHandler (which is naturally bounded by however many birds and sightings the
    // scheme has actually logged), this table's size only ever grows. A single unbounded export
    // request materializing the whole thing risks a multi-hundred-MB in-memory list (and the
    // XLSX writer needs it all in memory regardless — there's no streaming spreadsheet format).
    // This is a blunt safety limit, not a product feature: it fails loudly and cheaply (a row
    // count, before building any row content) rather than letting the process OOM on a request
    // that was always going to fail once the table grew large enough. See ExportOptions for why
    // the cap differs by format.
    private readonly IApplicationDbContext dbContext;
    private readonly ExportOptions options;

    public ExportVisitorsQueryHandler(IApplicationDbContext dbContext, ExportOptions options)
    {
        this.dbContext = dbContext;
        this.options = options;
    }

    public async Task<ExportData> Handle(ExportVisitorsQuery request, CancellationToken cancellationToken)
    {
        var baseQuery = this.dbContext.Visitors.AsNoTracking();
        if (request.Since is { } since)
        {
            var cutoff = BritishCulture.UkMidnightToUtc(since);
            baseQuery = baseQuery.Where(v => v.Ts >= cutoff);
        }

        var maxRows = request.Format == ExportFormat.Xlsx ? this.options.MaxXlsxRows : this.options.MaxCsvRows;
        var totalCount = await baseQuery.CountAsync(cancellationToken);
        if (totalCount > maxRows)
        {
            var suggestion = request.Since is null
                ? " Pass a 'since' date to narrow the export, or export directly from the database instead."
                : " Export directly from the database instead.";
            throw new BadRequestException(
                ErrorCodes.ExportTooLarge,
                $"There are {totalCount:N0} visitor records — too many to export in one request " +
                    $"(limit {maxRows:N0}).{suggestion}");
        }

        // Streamed row-by-row (AsAsyncEnumerable, not ToListAsync) and converted to its final
        // string[] shape as each row arrives, rather than materializing the whole projected
        // result set as one intermediate list and only then transforming it — each source row
        // becomes garbage-collectible immediately after conversion instead of every one of them
        // staying alive for the full duration of a second pass over the entire table.
        var query = baseQuery
            .OrderByDescending(v => v.Ts)
            .Select(v => new
            {
                v.Ip,
                v.Country,
                v.City,
                v.Ts,
                v.IsMobile,
                v.IsDataSubmitted,
                v.IsPhotoSubmitted,
                v.IsEmailSubmitted,
            });

        var rows = new List<IReadOnlyList<string>>(totalCount);
        await foreach (var v in query.AsAsyncEnumerable().WithCancellation(cancellationToken))
        {
            rows.Add(new[]
            {
                v.Ip ?? string.Empty,
                v.Country ?? string.Empty,
                v.City ?? string.Empty,
                v.Ts.ToBritishDateTime(),
                YesNo(v.IsMobile),
                YesNo(v.IsDataSubmitted),
                YesNo(v.IsPhotoSubmitted),
                YesNo(v.IsEmailSubmitted),
            });
        }

        return new(Headers, rows);
    }

    private static string YesNo(bool value) => value ? "Yes" : "No";
}
