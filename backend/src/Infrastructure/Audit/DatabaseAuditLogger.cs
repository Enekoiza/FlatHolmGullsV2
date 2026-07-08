namespace Infrastructure.Audit;

using Application.Abstractions;
using Domain.Entities;
using Infrastructure.Persistence;
using Microsoft.Extensions.Logging;

public sealed class DatabaseAuditLogger : IAuditLogger
{
    private readonly FlatHolmGullsDbContext dbContext;
    private readonly IDateTimeProvider clock;
    private readonly ILogger<DatabaseAuditLogger> logger;

    public DatabaseAuditLogger(FlatHolmGullsDbContext dbContext, IDateTimeProvider clock, ILogger<DatabaseAuditLogger> logger)
    {
        this.dbContext = dbContext;
        this.clock = clock;
        this.logger = logger;
    }

    public async Task WriteAsync(AuditEntry entry, CancellationToken cancellationToken)
    {
        try
        {
            this.dbContext.AuditLogs.Add(new AuditLog
            {
                Message = entry.Message,
                Ts = this.clock.UtcNow,
                Type = entry.Type,
                Class = entry.Class,
                Method = entry.Method,
            });

            await this.dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            this.logger.LogWarning(ex, "Failed to write audit entry for {Class}.{Method}", entry.Class, entry.Method);
        }
    }
}
