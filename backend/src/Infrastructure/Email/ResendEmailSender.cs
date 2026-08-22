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
        // Resend deduplicates by this key for 24h: if a retry follows a response that was lost
        // after Resend had already accepted and sent the email, the retry is a no-op instead of
        // a second, duplicate email.
        request.Headers.Add("Idempotency-Key", message.IdempotencyKey);

        using var response = await this.httpClient.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            var body = await response.Content.ReadAsStringAsync(cancellationToken);
            this.logger.LogWarning(
                "Resend rejected the email to {To} ({Status}): {Body}", message.To, (int)response.StatusCode, body);

            // Throwing (rather than just logging) lets the queue processor retry a transient
            // rejection — a 5xx from Resend, or the transport failures HttpRequestException/
            // TaskCanceledException also represent, none of which say anything about the
            // request itself. A 4xx means Resend looked at this exact request and rejected it
            // (a malformed address, a bad API key) — retrying it verbatim, as
            // EmailQueueProcessor.SendWithRetriesAsync's classification enforces, would only
            // reproduce the same rejection twice more before giving up anyway.
            response.EnsureSuccessStatusCode();
        }
    }
}
