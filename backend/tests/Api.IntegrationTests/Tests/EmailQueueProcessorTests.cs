namespace Api.IntegrationTests.Tests;

using System.Collections.Concurrent;
using System.Diagnostics;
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
    // Bundles everything a test needs to tear down — used inside `await using` in every test so
    // a failed assertion still stops the background loop and disposes the ServiceProvider,
    // instead of leaking a live processor for the rest of the test run.
    private sealed class Harness : IAsyncDisposable
    {
        public required EmailQueue Queue { get; init; }
        public required EmailQueueProcessor Processor { get; init; }
        public required ServiceProvider Provider { get; init; }

        public async ValueTask DisposeAsync()
        {
            using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            try
            {
                await this.Processor.StopAsync(stopTimeout.Token);
            }
            catch (OperationCanceledException)
            {
                // Best-effort teardown — a wedged processor shouldn't hang the whole test run.
            }

            this.Processor.Dispose();
            await this.Provider.DisposeAsync();
        }
    }

    private static Harness CreateHarness(IEmailSender sender)
    {
        var services = new ServiceCollection();
        services.AddSingleton(sender);
        var provider = services.BuildServiceProvider();
        var queue = new EmailQueue();
        var processor = new EmailQueueProcessor(queue, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EmailQueueProcessor>.Instance);
        return new Harness { Queue = queue, Processor = processor, Provider = provider };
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
        // Fails the first two attempts with a 5xx, succeeds on the third — within
        // EmailQueueProcessor's own retry budget (2 retries after the first attempt).
        var sender = new ScriptedSender((_, attempt) =>
            attempt < 3 ? new HttpRequestException("boom", null, HttpStatusCode.BadGateway) : null);
        await using var harness = CreateHarness(sender);

        await harness.Processor.StartAsync(CancellationToken.None);
        await harness.Queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count == 3);

        sender.Calls.Count.ShouldBe(3);
    }

    [Fact]
    public async Task A_4xx_failure_is_not_retried()
    {
        var sender = new ScriptedSender((_, _) => new HttpRequestException("bad request", null, HttpStatusCode.BadRequest));
        await using var harness = CreateHarness(sender);

        await harness.Processor.StartAsync(CancellationToken.None);
        await harness.Queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count >= 1);
        // Give a would-be retry a chance to fire before asserting it didn't — the shortest retry
        // delay is 2s, so 500ms of silence is enough to distinguish "never retried" from "retry
        // hasn't fired yet".
        await Task.Delay(500);

        sender.Calls.Count.ShouldBe(1);
    }

    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    public async Task A_429_or_408_is_retried_like_a_transient_failure(HttpStatusCode status)
    {
        var sender = new ScriptedSender((_, attempt) => attempt < 2 ? new HttpRequestException("boom", null, status) : null);
        await using var harness = CreateHarness(sender);

        await harness.Processor.StartAsync(CancellationToken.None);
        await harness.Queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count == 2);

        sender.Calls.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Every_retry_of_the_same_message_carries_the_same_idempotency_key()
    {
        var sender = new ScriptedSender((_, attempt) =>
            attempt < 2 ? new HttpRequestException("boom", null, HttpStatusCode.ServiceUnavailable) : null);
        await using var harness = CreateHarness(sender);

        await harness.Processor.StartAsync(CancellationToken.None);
        await harness.Queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));

        await WaitUntilAsync(() => sender.Calls.Count == 2);

        var keys = sender.Calls.Select(c => c.IdempotencyKey).Distinct().ToList();
        keys.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task StopAsync_returns_promptly_once_the_queue_is_already_drained()
    {
        var sender = new ScriptedSender((_, _) => null);
        await using var harness = CreateHarness(sender);

        await harness.Processor.StartAsync(CancellationToken.None);
        await harness.Queue.EnqueueAsync(new EmailMessage("a@example.test", "Subject", "<p>Hi</p>"));
        await WaitUntilAsync(() => sender.Calls.Count == 1);

        // Regression guard: StopAsync used to always burn its full 10s drain timeout because
        // ReadAllAsync had no way to know the backlog was actually empty. With the queue's
        // writer completed on shutdown, an already-drained queue should stop in well under that.
        var stopwatch = Stopwatch.StartNew();
        using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await harness.Processor.StopAsync(stopTimeout.Token);
        stopwatch.Stop();

        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task StopAsync_does_not_throw_when_Dispose_already_ran()
    {
        // Regression guard for a CI-reproduced race: when the host tears this service down
        // through more than one path at once, Dispose() can dispose the internal drain-cancel
        // token before StopAsync's own finally block gets to cancel it — StopAsync must swallow
        // that (and any other shutdown failure), not propagate it, since the host aggregates and
        // rethrows any hosted service's StopAsync exception.
        var sender = new ScriptedSender((_, _) => null);
        var services = new ServiceCollection();
        services.AddSingleton<IEmailSender>(sender);
        var provider = services.BuildServiceProvider();
        var queue = new EmailQueue();
        var processor = new EmailQueueProcessor(queue, provider.GetRequiredService<IServiceScopeFactory>(), NullLogger<EmailQueueProcessor>.Instance);

        await processor.StartAsync(CancellationToken.None);
        processor.Dispose();

        using var stopTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await Should.NotThrowAsync(() => processor.StopAsync(stopTimeout.Token));

        await provider.DisposeAsync();
    }

    private static async Task WaitUntilAsync(Func<bool> condition, int timeoutMs = 20_000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (!condition() && stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            await Task.Delay(25);
        }

        condition().ShouldBeTrue("Condition was not met within the timeout.");
    }
}
