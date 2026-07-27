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
        var response = await next();

        var requestType = typeof(TRequest);
        if (requestType.Name.EndsWith("Command", StringComparison.Ordinal) && request is not IAuditExempt && request is not ISelfAudited)
        {
            await this.auditLogger.WriteAsync(
                new AuditEntry(
                    Message: $"Handled {requestType.Name}",
                    Type: "Command",
                    Class: requestType.FullName ?? requestType.Name,
                    Method: "Handle"),
                cancellationToken);
        }

        return response;
    }
}
