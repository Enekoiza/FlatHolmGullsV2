namespace Infrastructure.Persistence;

using Application.Abstractions;
using Microsoft.EntityFrameworkCore;

public sealed class ApplicationDbContextFactory : IApplicationDbContextFactory
{
    private readonly IDbContextFactory<FlatHolmGullsDbContext> dbContextFactory;

    public ApplicationDbContextFactory(IDbContextFactory<FlatHolmGullsDbContext> dbContextFactory)
    {
        this.dbContextFactory = dbContextFactory;
    }

    public async Task<IApplicationDbContext> CreateDbContextAsync(CancellationToken cancellationToken = default) =>
        await this.dbContextFactory.CreateDbContextAsync(cancellationToken);
}
