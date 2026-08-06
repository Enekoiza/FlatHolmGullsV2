namespace Application.Abstractions;

/// <summary>
/// Creates short-lived, independent <see cref="IApplicationDbContext"/> instances for handlers
/// that need to run several queries concurrently — a single DbContext isn't safe to use from
/// more than one operation at a time. Callers own the returned instance and must dispose it
/// (e.g. via <c>await using</c>).
/// </summary>
public interface IApplicationDbContextFactory
{
    Task<IApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default);
}
