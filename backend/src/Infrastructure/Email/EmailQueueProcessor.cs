namespace Infrastructure.Email;

using Application.Abstractions;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class EmailQueueProcessor : BackgroundService
{
    private static readonly TimeSpan[] RetryDelays = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(10)];

    private readonly EmailQueue queue;
    private readonly IServiceScopeFactory scopeFactory;
    private readonly ILogger<EmailQueueProcessor> logger;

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
        try
        {
            await foreach (var message in this.queue.Reader.ReadAllAsync(stoppingToken))
            {
                await this.SendWithRetriesAsync(message, stoppingToken);
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown — the host is stopping.
        }
    }

    private async Task SendWithRetriesAsync(EmailMessage message, CancellationToken stoppingToken)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                using var scope = this.scopeFactory.CreateScope();
                var sender = scope.ServiceProvider.GetRequiredService<IEmailSender>();
                await sender.SendAsync(message, stoppingToken);
                return;
            }
            catch (Exception exception) when (attempt < RetryDelays.Length)
            {
                this.logger.LogWarning(
                    exception, "Failed to send queued email to {To} (attempt {Attempt}); retrying.", message.To, attempt + 1);
                await Task.Delay(RetryDelays[attempt], stoppingToken);
            }
            catch (Exception exception)
            {
                this.logger.LogWarning(exception, "Failed to send queued email to {To} after {Attempts} attempts.", message.To, attempt + 1);
                return;
            }
        }
    }
}
