namespace Infrastructure.Email;

using System.Net;
using Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class EmailQueueProcessor : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

    // A 429 says nothing is wrong with the message, only that it came too soon, so it is given
    // one more, longer wait than other failures.
    private static readonly TimeSpan[] ThrottledRetryDelays = [.. RetryDelays, TimeSpan.FromSeconds(30)];

    // Bounded independently of the host's own shutdown timeout (HostOptions.ShutdownTimeout,
    // default 30s and itself configurable) — this is specifically how long ExecuteAsync gets to
    // keep draining the queue after shutdown begins, before this class gives up on it itself.
    private static readonly TimeSpan ShutdownDrainTimeout = TimeSpan.FromSeconds(10);

    private readonly EmailQueue queue;
    private readonly IServiceScopeFactory scopeFactory;
    private readonly ILogger<EmailQueueProcessor> logger;
    private readonly TimeProvider clock;
    private readonly TimeSpan sendInterval;

    // Only touched by the single ExecuteAsync loop.
    private long? lastAttemptTimestamp;

    // Deliberately its own token, not the one ExecuteAsync(stoppingToken) receives — see
    // StopAsync below.
    private readonly CancellationTokenSource drainCts = new();

    // IEmailSender is a typed HttpClient (transient, meant to be short-lived) — capturing one
    // directly in this singleton's constructor would pin a single HttpClientFactory handler for
    // the whole process lifetime instead of letting it rotate. Resolving a fresh instance per
    // message from its own scope avoids that.
    public EmailQueueProcessor(
        EmailQueue queue,
        IServiceScopeFactory scopeFactory,
        ILogger<EmailQueueProcessor> logger,
        IOptions<ResendOptions> options,
        TimeProvider? clock = null)
    {
        this.queue = queue;
        this.scopeFactory = scopeFactory;
        this.logger = logger;
        this.clock = clock ?? TimeProvider.System;

        var perSecond = options.Value.MaxEmailsPerSecond;
        this.sendInterval = perSecond > 0 ? TimeSpan.FromSeconds(1 / perSecond) : TimeSpan.Zero;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Reads with drainCts.Token, not stoppingToken: a plain stoppingToken cancellation on
        // host shutdown would abort mid-send and abandon anything still sitting in the channel
        // (an observer's already-triggered notification email) with no chance to actually go
        // out. StopAsync below cancels drainCts itself once ExecuteAsync has had a bounded grace
        // period to drain what's already queued, or the drain timeout elapses — whichever is
        // first — so this loop still always terminates.
        //
        // Read into a local once, rather than dereferencing this.drainCts.Token per iteration:
        // the CancellationTokenSource itself gets disposed by Dispose() once StopAsync has
        // finished with it, and re-reading .Token (or .IsCancellationRequested) on a disposed
        // source throws ObjectDisposedException — which, mid-loop, would fault this method
        // instead of the clean cancellation the try/catch below is written to expect. A
        // CancellationToken struct copied out beforehand stays valid to read after that.
        var drainToken = this.drainCts.Token;
        try
        {
            await foreach (var message in this.queue.Reader.ReadAllAsync(drainToken))
            {
                try
                {
                    await this.SendWithRetriesAsync(message, drainToken);
                }
                catch (OperationCanceledException) when (drainToken.IsCancellationRequested)
                {
                    // Shutdown interrupted a pacing or retry backoff delay — SendWithRetriesAsync's own
                    // cancellation handling only covers cancellation during the send itself, not
                    // during Task.Delay between attempts (a delay awaited from inside a catch
                    // block can't be caught by that same try's other catch clauses). Logged here,
                    // at the one place that still sees it, instead of the message silently
                    // vanishing with no record of why it was never sent.
                    this.logger.LogWarning(
                        "Abandoned queued email to {To}: shutdown interrupted a pacing or retry delay.", message.To);
                    throw;
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        // Signals "no more work is coming" so ExecuteAsync's ReadAllAsync can actually complete
        // once the backlog is empty, instead of sitting in WaitToReadAsync for a message that
        // will never arrive — without this, the WaitAsync below always burns its full timeout
        // and always logs the "messages were dropped" warning, even when nothing was dropped.
        this.queue.Complete();

        // The host awaits every hosted service's StopAsync and aggregates+rethrows any exception
        // (Host.StopAsync -> "One or more hosted services failed to stop."), so this must never
        // propagate — a background service failing to stop cleanly must not make an otherwise
        // graceful shutdown look like a failure (systemd sees a failed stop) or, in the test
        // suite, fault WebApplicationFactory's teardown for the whole run. Confirmed by CI
        // reproduction: Dispose() and this method's own drainCts.CancelAsync() below can run
        // concurrently when the host tears this service down through more than one path at once,
        // racing which of them disposes drainCts first — logging and returning here covers that
        // (and any other unexpected failure during shutdown) without having to enumerate every
        // individual race by hand.
        try
        {
            using var drainTimeout = new CancellationTokenSource(ShutdownDrainTimeout);
            try
            {
                // ExecuteTask is set once StartAsync has run (i.e. always, by the time the host
                // calls StopAsync) — awaited here so shutdown actually waits for the drain
                // instead of racing it.
                await (this.ExecuteTask ?? Task.CompletedTask).WaitAsync(drainTimeout.Token);
            }
            catch (OperationCanceledException)
            {
                this.logger.LogWarning(
                    "Email queue did not finish draining within {Timeout}; remaining messages were dropped.",
                    ShutdownDrainTimeout);
            }
            finally
            {
                await this.drainCts.CancelAsync();
            }

            await base.StopAsync(cancellationToken);
        }
        catch (Exception exception)
        {
            this.logger.LogError(exception, "Failed to stop the email queue processor cleanly.");
        }
    }

    public override void Dispose()
    {
        try
        {
            this.drainCts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // StopAsync's own drainCts.CancelAsync() may have already disposed it, if Dispose()
            // and StopAsync() are invoked concurrently by different host teardown paths — see the
            // comment in StopAsync.
        }

        this.drainCts.Dispose();
        base.Dispose();
    }

    private async Task SendWithRetriesAsync(EmailMessage message, CancellationToken drainToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            await this.WaitForSendSlotAsync(drainToken);

            try
            {
                using var scope = this.scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
                await sender.SendAsync(message, drainToken);
                return;
            }
            catch (OperationCanceledException) when (drainToken.IsCancellationRequested)
            {
                // The drain window closed (or the process is exiting) mid-send — not a
                // transient failure to retry, just stop.
                throw;
            }
            catch (Exception exception) when (attempt < RetryDelaysFor(exception).Length && IsRetryable(exception))
            {
                this.logger.LogWarning(
                    exception, "Failed to send queued email to {To} (attempt {Attempt}); retrying.", message.To, attempt + 1);
                await Task.Delay(RetryDelaysFor(exception)[attempt], this.clock, drainToken);
            }
            catch (Exception exception)
            {
                // Either every retry was exhausted, or the failure isn't retryable at all (see
                // IsRetryable) — a 4xx means the provider looked at this exact request and
                // rejected it (a malformed address, a revoked API key); resending the identical
                // request would only reproduce the same rejection.
                this.logger.LogWarning(exception, "Failed to send queued email to {To} after {Attempts} attempts.", message.To, attempt + 1);
                return;
            }
        }
    }

    // Spaces out every attempt, retries included.
    private async Task WaitForSendSlotAsync(CancellationToken drainToken)
    {
        if (this.lastAttemptTimestamp is { } last)
        {
            var remaining = this.sendInterval - this.clock.GetElapsedTime(last);
            if (remaining > TimeSpan.Zero)
            {
                await Task.Delay(remaining, this.clock, drainToken);
            }
        }

        this.lastAttemptTimestamp = this.clock.GetTimestamp();
    }

    private static TimeSpan[] RetryDelaysFor(Exception exception) =>
        exception is HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests }
            ? ThrottledRetryDelays
            : RetryDelays;

    // Retryable: a 5xx or connectionless response from the provider, any transport-level failure
    // (DNS, socket, the HttpClient's own request timeout), or a 429/408 — those two are pure
    // back-pressure/timing signals (Resend's own rate limit, or a request that took too long),
    // not the provider evaluating and rejecting this request's content. Not retryable: any other
    // 4xx, which means the provider looked at this exact request and rejected it (a malformed
    // address, a revoked API key); resending an unchanged request can only reproduce the same
    // rejection.
    private static bool IsRetryable(Exception exception) =>
        exception switch
        {
            HttpRequestException
            {
                StatusCode: null
                    or HttpStatusCode.RequestTimeout
                    or HttpStatusCode.TooManyRequests
                    or >= HttpStatusCode.InternalServerError,
            } => true,
            HttpRequestException => false,
            _ => true,
        };
}
