namespace Infrastructure.Email;

using System.Threading.Channels;
using Application.Abstractions;

public sealed class EmailQueue : IEmailQueue
{
    // Bounded rather than unbounded: EmailQueueProcessor sends (and retries) strictly one
    // message at a time, so a Resend outage can back this queue up for as long as the outage
    // lasts. Each stuck message holds the queue for up to 3 attempts with 2 + 10 s between them
    // (12 s), or 4 attempts with 2 + 10 + 30 s (42 s) when Resend answers 429, and every attempt
    // can itself take up to the 10 s HttpClient timeout. The pacing gap (1 / MaxEmailsPerSecond,
    // 0.5 s by default) is counted from the start of the previous attempt, so at the default rate
    // the retry delays already cover it. An unbounded channel would grow without limit for the
    // whole outage. DropOldest (rather than
    // Wait) keeps EnqueueAsync from ever blocking the request that's awaiting it — a public
    // sighting submission enqueuing a subscriber notification must never hang because the email
    // backlog is full; losing the oldest queued email under an already-abnormal backlog is an
    // acceptable, bounded degradation.
    private readonly Channel<EmailMessage> channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(1000) { SingleReader = true, FullMode = BoundedChannelFullMode.DropOldest });

    public ChannelReader<EmailMessage> Reader => this.channel.Reader;

    public async ValueTask EnqueueAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        // WriteAsync throws ChannelClosedException once Complete() has run (see below) — either
        // synchronously or via the returned ValueTask, depending on timing — once a request still
        // in flight during shutdown enqueues a notification, it must not fail because of that;
        // the message is simply dropped, same as it would be if the process exited a moment
        // later anyway.
        try
        {
            await this.channel.Writer.WriteAsync(message, cancellationToken);
        }
        catch (ChannelClosedException)
        {
        }
    }

    // Called by EmailQueueProcessor.StopAsync so its drain loop (reading via ReadAllAsync) has
    // something to actually complete on — without this, ReadAllAsync only ever ends via
    // cancellation, so a shutdown drain can never finish early even once the backlog is empty;
    // it always burns its full grace period waiting for a message that will never come.
    public void Complete() => this.channel.Writer.TryComplete();
}
