namespace Application.Common.Behaviours;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;

public sealed class AuditBehaviour<TRequest, TResponse>
    : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private const int MaxFileNameLength = 100;

    // Fixed System.IO.Packaging text for a missing part. It is the only cause message copied to the
    // audit log, because any other may quote a cell.
    private const string MissingPartMessage = "Specified part does not exist in the package.";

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
        catch (Exception ex) when (request is IImportCommand import && ex is not OperationCanceledException)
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
        // Only the file name: a client may send a full path, which can name a person.
        var name = import.FileName[(import.FileName.LastIndexOfAny(['/', '\\']) + 1)..];
        var prefix = $"Import of \"{SingleLine(name, MaxFileNameLength)}\" failed:";

        // Anything but a BadRequestException is unexpected, and its message can carry row data
        // (a database error quotes the offending value, an email address included).
        if (ex is not BadRequestException)
        {
            var warning = import.MayFailAfterSaving ? "; some rows may already have been saved" : string.Empty;
            return $"{prefix} unexpected error ({ex.GetType().Name}){warning}";
        }

        return ex.InnerException switch
        {
            null => $"{prefix} {ex.Message}",
            InvalidOperationException { Message: MissingPartMessage } =>
                $"{prefix} {ex.Message} (cause: {nameof(InvalidOperationException)}: {MissingPartMessage})",
            { } cause => $"{prefix} {ex.Message} (cause: {cause.GetType().Name})",
        };
    }

    private static string SingleLine(string value, int maxLength)
    {
        var line = string.Create(value.Length, value, static (chars, source) =>
        {
            for (var i = 0; i < chars.Length; i++)
            {
                chars[i] = char.IsControl(source[i]) ? ' ' : source[i];
            }
        });

        return line.Length <= maxLength ? line : line[..maxLength];
    }
}
