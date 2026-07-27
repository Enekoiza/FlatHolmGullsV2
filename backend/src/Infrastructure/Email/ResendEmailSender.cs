namespace Infrastructure.Email;

using System.Net.Http.Headers;
using System.Net.Http.Json;
using Application.Abstractions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

public sealed class ResendEmailSender : IEmailSender
{
    private readonly HttpClient httpClient;
    private readonly ResendOptions options;
    private readonly ILogger<ResendEmailSender> logger;

    public ResendEmailSender(
        HttpClient httpClient,
        IOptions<ResendOptions> options,
        ILogger<ResendEmailSender> logger)
    {
        this.httpClient = httpClient;
        this.options = options.Value;
        this.logger = logger;
    }

    public async Task SendAsync(EmailMessage message, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(this.options.ApiKey))
        {
            this.logger.LogWarning("Resend is not configured (Resend:ApiKey); skipping email to {To}.", message.To);
            return;
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, "emails")
        {
            Content = JsonContent.Create(new
            {
                from = $"{this.options.FromName} <{this.options.FromEmail}>",
                to = new[] { message.To },
                subject = message.Subject,
                html = message.Html,
            }),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", this.options.ApiKey);

        var response = await this.httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            this.logger.LogWarning(
                "Resend rejected the email to {To} ({Status}): {Body}", message.To, (int)response.StatusCode, body);

            // Throwing (rather than just logging) lets the queue processor retry a transient
            // rejection (e.g. a momentary 429 or 5xx from Resend) instead of silently dropping
            // the notification on the first attempt.
            response.EnsureSuccessStatusCode();
        }
    }
}
