namespace Application.Common.Behaviours;

using Application.Abstractions;
using MediatR;

public sealed class AuditBehaviour<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly IAuditLogger auditLogger;

    public AuditBehaviour(IAuditLogger auditLogger)
    {
        this.auditLogger = auditLogger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken)
    {
        var requestType = typeof(TRequest);
        TResponse response;
        try
        {
            response = await next();
        }
        catch (Exception ex) when (request is IImportCommand import)
        {
            // CancellationToken.None: the failure must be recorded even if the client has gone.
            await this.auditLogger.WriteAsync(
                new AuditEntry(
                    Message: FailedImportMessage(import, ex),
                    Type: "ImportFailed",
                    Class: requestType.FullName ?? requestType.Name,
                    Method: "Handle"),
                CancellationToken.None);
            throw;
        }

        if (requestType.Name.EndsWith("Command", StringComparison.Ordinal) && request is not IAuditExempt && request is not ISelfAudited)
        {
            // CancellationToken.None: this runs after next(), i.e. after the command has already
            // committed. A client that disconnected in the meantime must not cause the audit trail to
            // lose a change that really happened (DatabaseAuditLogger swallows the cancellation as a
            // warning). Same reasoning as the post-commit cache eviction in NewsEndpoints.
            await this.auditLogger.WriteAsync(
                new AuditEntry(
                    Message: $"Handled {requestType.Name}",
                    Type: "Command",
                    Class: requestType.FullName ?? requestType.Name,
                    Method: "Handle"),
                CancellationToken.None);
        }

        return response;
    }

    private static string FailedImportMessage(IImportCommand import, Exception ex)
    {
        var cause = ex.InnerException ?? ex;
        return $"Import of \"{import.FileName}\" failed: {ex.Message} (cause: {cause.GetType().Name}: {cause.Message})";
    }
}
