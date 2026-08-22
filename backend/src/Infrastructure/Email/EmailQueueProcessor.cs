namespace Infrastructure.Email;

using System.Net;
using Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class EmailQueueProcessor : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

    // Bounded independently of the host's own shutdown timeout (HostOptions.ShutdownTimeout,
    // default 30s and itself configurable) — this is specifically how long ExecuteAsync gets to
    // keep draining the queue after shutdown begins, before this class gives up on it itself.
    private static readonly TimeSpan ShutdownDrainTimeout = TimeSpan.FromSeconds(10);

    private readonly EmailQueue queue;
    private readonly IServiceScopeFactory scopeFactory;
    private readonly ILogger<EmailQueueProcessor> logger;

    // Deliberately its own token, not the one ExecuteAsync(stoppingToken) receives — see
    // StopAsync below.
    private readonly CancellationTokenSource drainCts = new();

    // IEmailSender is a typed HttpClient (transient, meant to be short-lived) — capturing one
    // directly in this singleton's constructor would pin a single HttpClientFactory handler for
    // the whole process lifetime instead of letting it rotate. Resolving a fresh instance per
    // message from its own scope avoids that.
    public EmailQueueProcessor(EmailQueue queue, IServiceScopeFactory scopeFactory, ILogger<EmailQueueProcessor> logger)
    {
        this.queue = queue;
        this.scopeFactory = scopeFactory;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Reads with drainCts.Token, not stoppingToken: a plain stoppingToken cancellation on
        // host shutdown would abort mid-send and abandon anything still sitting in the channel
        // (an observer's already-triggered notification email) with no chance to actually go
        // out. StopAsync below cancels drainCts itself once ExecuteAsync has had a bounded grace
        // period to drain what's already queued, or the drain timeout elapses — whichever is
        // first — so this loop still always terminates.
        try
        {
            await foreach (var message in this.queue.Reader.ReadAllAsync(this.drainCts.Token))
            {
                await this.SendWithRetriesAsync(message, this.drainCts.Token);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown.
        }
    }

    public override async Task StopAsync(CancellationToken cancellationToken)
    {
        using var drainTimeout = new CancellationTokenSource(ShutdownDrainTimeout);
        try
        {
            // ExecuteTask is set once StartAsync has run (i.e. always, by the time the host
            // calls StopAsync) — awaited here so shutdown actually waits for the drain instead
            // of racing it.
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

    public override void Dispose()
    {
        this.drainCts.Dispose();
        base.Dispose();
    }

    private async Task SendWithRetriesAsync(EmailMessage message, CancellationToken drainToken)
    {
        for (var attempt = 0; ; attempt++)
        {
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
            catch (Exception exception) when (attempt < RetryDelays.Length && IsRetryable(exception))
            {
                this.logger.LogWarning(
                    exception, "Failed to send queued email to {To} (attempt {Attempt}); retrying.", message.To, attempt + 1);
                await Task.Delay(RetryDelays[attempt], drainToken);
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

    // Retryable: a 5xx or connectionless response from the provider, or any transport-level
    // failure (DNS, socket, the HttpClient's own request timeout) — none of these say anything
    // about whether the request itself was valid. Not retryable: a 4xx, which means the provider
    // received and evaluated this exact request and rejected it; retrying an unchanged request
    // can only reproduce the same rejection.
    private static bool IsRetryable(Exception exception) =>
        exception switch
        {
            HttpRequestException { StatusCode: null or >= HttpStatusCode.InternalServerError } => true,
            HttpRequestException => false,
            _ => true,
        };
}
