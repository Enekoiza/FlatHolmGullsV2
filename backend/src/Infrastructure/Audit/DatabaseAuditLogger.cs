namespace Infrastructure.Audit;

using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

public sealed class DatabaseAuditLogger : IAuditLogger
{
    private readonly IDbContextFactory<FlatHolmGullsDbContext> dbContextFactory;
    private readonly IDateTimeProvider clock;
    private readonly ILogger<DatabaseAuditLogger> logger;

    // A factory-created DbContext, not the request-scoped one, deliberately: AuditBehaviour
    // runs after the request handler, on the same scoped DbContext. If the handler's own
    // SaveChangesAsync already failed and was caught (e.g. a concurrent-submission race), that
    // DbContext's change tracker still holds the failed entities — reusing it here would
    // re-attempt (and re-fail) the same insert, silently losing the audit entry.
    public DatabaseAuditLogger(
        IDbContextFactory<FlatHolmGullsDbContext> dbContextFactory,
        IDateTimeProvider clock,
        ILogger<DatabaseAuditLogger> logger)
    {
        this.dbContextFactory = dbContextFactory;
        this.clock = clock;
        this.logger = logger;
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            await using var dbContext = await this.dbContextFactory.CreateDbContextAsync(cancellationToken);

            dbContext.AuditLogs.Add(new AuditLog
            {
                Message = entry.Message,
                Ts = this.clock.UtcNow,
                Type = entry.Type,
                Class = entry.Class,
                Method = entry.Method,
            });

            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            this.logger.LogWarning(ex, "Failed to write audit entry for {Class}.{Method}", entry.Class, entry.Method);
        }
    }
}
