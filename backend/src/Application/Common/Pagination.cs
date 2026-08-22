namespace Application.Common;

public static class Pagination
{
    /// <summary>
    /// Clamps a requested page/page-size into safe bounds and computes the row offset to skip.
    /// Page has no upper bound (a deliberately out-of-range page must still return an empty page,
    /// not an error), so (page - 1) * pageSize is computed in long and capped back into int's
    /// range — otherwise a large enough page number overflows int, and MySQL rejects a negative
    /// OFFSET with a query error instead of the empty result an out-of-range page should produce.
    /// Skip(int.MaxValue) is exactly as empty a result as the true, unrepresentable skip count
    /// would have produced.
    /// </summary>
    public static (int Page, int PageSize, int Skip) Clamp(int requestedPage, int requestedPageSize, int maxPageSize)
    {
        var page = Math.Max(1, requestedPage);
        var pageSize = Math.Clamp(requestedPageSize, 1, maxPageSize);
        var skip = (long)(page - 1) * pageSize;
        var boundedSkip = skip > int.MaxValue ? int.MaxValue : (int)skip;
        return (page, pageSize, boundedSkip);
    }
}
