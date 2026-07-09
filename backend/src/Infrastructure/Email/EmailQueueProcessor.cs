namespace Infrastructure.Email;

using Application.Abstractions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

public sealed class EmailQueueProcessor : BackgroundService
{
    private readonly EmailQueue queue;
    private readonly IEmailSender sender;
    private readonly ILogger<EmailQueueProcessor> logger;

    public EmailQueueProcessor(EmailQueue queue, IEmailSender sender, ILogger<EmailQueueProcessor> logger)
    {
        this.queue = queue;
        this.sender = sender;
        this.logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var message in this.queue.Reader.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await this.sender.SendAsync(message, stoppingToken);
                }
                catch (Exception exception)
                {
                    this.logger.LogWarning(exception, "Failed to send queued email to {To}.", message.To);
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Normal shutdown — the host is stopping.
        }
    }
}
