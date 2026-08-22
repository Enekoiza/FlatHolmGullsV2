namespace Api.IntegrationTests.Tests;

using System.Collections.Concurrent;
using System.Net;
using Application.Abstractions;
using Infrastructure.Email;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Xunit;

/// <summary>
/// EmailQueueProcessor is a BackgroundService, not exercised by any WebApplicationFactory-based
/// test (the app-wide FakeEmailSender bypasses it entirely) — these drive it directly against a
/// real Channel-backed EmailQueue and a scriptable fake sender.
/// </summary>
public sealed class EmailQueueProcessorTests
{
    private static EmailQueueProcessor CreateProcessor(EmailQueue queue, IEmailSender sender)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sender);
        var provider = services.BuildServiceProvider();
        return new EmailQueueProcessor(queue, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EmailQueueProcessor>.Instance);
    }

    private sealed class ScriptedSender(Func<EmailMessage, int, Exception?> nextException) : IEmailSender
    {
        public ConcurrentQueue<(EmailMessage Message, string IdempotencyKey)> Calls { get; } = new();
        private int attempts;

        public Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
        {
            var attempt = Interlocked.Increment(ref this.attempts);
            this.Calls.Enqueue((message, message.IdempotencyKey));
            var exception = nextException(message, attempt);
            if (exception is not null)
            {
                throw exception;
            }

            return Task.CompletedTask;
        }
    }

    [Fact]
    public async Task A_5xx_failure_is_retried_and_eventually_succeeds()
    {
        var queue = new EmailQueue();
        // Fails the first two attempts with a 5xx, succeeds on the third — within
        // EmailQueueProcessor's own retry budget (2 retries after the first attempt).
        var sender = new ScriptedSender((_, attempt) =>
            attempt < 3 ? new HttpRequestException("boom", null, HttpStatusCode.BadGateway) : null);
        var processor = CreateProcessor(queue, sender);

        await processor.StartAsync(CancellationToken.None);
        await queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count == 3);
        await processor.StopAsync(CancellationToken.None);

        sender.Calls.Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_4xx_failure_is_not_retried()
    {
        var queue = new EmailQueue();
        var sender = new ScriptedSender((_, _) => new HttpRequestException("bad request", null, HttpStatusCode.BadRequest));
        var processor = CreateProcessor(queue, sender);

        await processor.StartAsync(CancellationToken.None);
        await queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count >= 1);
        // Give a would-be retry a chance to fire before asserting it didn't — the shortest retry
        // delay is 2s, so 500ms of silence is enough to distinguish "never retried" from "retry
        // hasn't fired yet".
        await Task.Delay(500);
        await processor.StopAsync(CancellationToken.None);

        sender.Calls.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Every_retry_of_the_same_message_carries_the_same_idempotency_key()
    {
        var queue = new EmailQueue();
        var sender = new ScriptedSender((_, attempt) =>
            attempt < 2 ? new HttpRequestException("boom", null, HttpStatusCode.ServiceUnavailable) : null);
        var processor = CreateProcessor(queue, sender);

        await processor.StartAsync(CancellationToken.None);
        await queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count == 2);
        await processor.StopAsync(CancellationToken.None);

        var keys = sender.Calls.Select(c => c.IdempotencyKey).Distinct().ToList();
        keys.ShouldHaveSingleItem();
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 20_000)
    {
        var deadline = DateTime.UtcNow.AddMilliseconds(timeoutMs);
        while (!condition() && DateTime.UtcNow < deadline)
        {
            await Task.Delay(25);
        }

        condition().ShouldBeTrue("Condition was not met within the timeout.");
    }
}
