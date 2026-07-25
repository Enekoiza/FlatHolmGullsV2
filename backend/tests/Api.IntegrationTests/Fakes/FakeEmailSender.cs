namespace Api.IntegrationTests.Fakes;

using System.Collections.Concurrent;
using Application.Abstractions;

/// <summary>Replaces the real Resend client so tests never send real emails.</summary>
public sealed class FakeEmailSender : IEmailSender
{
    public ConcurrentBag<EmailMessage> Sent { get; } = [];

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        this.Sent.Add(message);
        return Task.CompletedTask;
    }
}
