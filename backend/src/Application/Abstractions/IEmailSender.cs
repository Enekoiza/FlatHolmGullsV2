namespace Application.Abstractions;

public interface IEmailSender
{
    Task SendAsync(EmailMessage message, CancellationToken cancellationToken);
}

public sealed record EmailMessage(string To, string Subject, string Html)
{
    // Generated once, at construction — the *same* EmailMessage instance is retried by
    // EmailQueueProcessor on transient failure, so this key stays fixed across every attempt for
    // one logical email. Passed to the provider (see ResendEmailSender) as an Idempotency-Key: if
    // an attempt's HTTP response is lost after the provider already accepted and sent the email
    // (a timeout, a dropped connection), the retry that follows carries the same key instead of
    // risking a second, duplicate email landing in the recipient's inbox.
    public string IdempotencyKey { get; init; } = Guid.NewGuid().ToString("N");
}
