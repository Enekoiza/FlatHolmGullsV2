namespace Api.IntegrationTests.Fakes;

using System.Collections.Concurrent;
using Application.Abstractions;

/// <summary>
/// Replaces the real <see cref="IEmailQueue"/> so enqueued messages are captured synchronously
/// instead of being handed to the background <c>EmailQueueProcessor</c>, which would otherwise
/// call the real Resend HTTP client from a hosted service the tests don't control.
/// </summary>
public sealed class FakeEmailQueue : IEmailQueue
{
    public ConcurrentBag<EmailMessage> Enqueued { get; } = [];

    public ValueTask EnqueueAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        this.Enqueued.Add(message);
        return ValueTask.CompletedTask;
    }
}
