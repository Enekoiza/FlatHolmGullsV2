namespace Infrastructure.Email;

using System.Threading.Channels;
using Application.Abstractions;

public sealed class EmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> channel = Channel.CreateUnbounded<EmailMessage>(
        new UnboundedChannelOptions { SingleReader = true });

    public ChannelReader<EmailMessage> Reader => this.channel.Reader;

    public ValueTask EnqueueAsync(EmailMessage message, CancellationToken cancellationToken = default) =>
        this.channel.Writer.WriteAsync(message, cancellationToken);
}
