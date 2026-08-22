namespace Application.Common;

public static class Pagination
{
    /// <summary>
    /// Clamps a requested page/page-size into safe bounds and computes the row offset to skip.
    /// Page has no upper bound (a deliberately out-of-range page must still return an empty page,
    /// not an error), so (page - 1) * pageSize is computed in long and capped back into int's
    /// range — otherwise a large enough page number overflows int, e.g. page=5,000,000 with
    /// pageSize=500 wraps to a negative number, which Skip() rejects with an ArgumentException
    /// (an unhandled 500) instead of the empty page an out-of-range page should return.
    /// Skip(int.MaxValue) is exactly as empty a result as the true, unrepresentable skip count
    /// would have produced.
    /// </summary>
    public static (int Page, int PageSize, int Skip) Clamp(int requestedPage, int requestedPageSize, int maxPageSize)
    {
        var page = Math.Max(1, requestedPage);
        var pageSize = Math.Clamp(requestedPageSize, 1, Math.Max(1, maxPageSize));
        var skip = (long)(page - 1) * pageSize;
        var boundedSkip = skip > int.MaxValue ? int.MaxValue : (int)skip;
        return (page, pageSize, boundedSkip);
    }
}
