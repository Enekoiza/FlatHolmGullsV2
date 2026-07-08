namespace Application.Features.Admin;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class SetSubscriberActiveCommandHandler : IRequestHandler<SetSubscriberActiveCommand>
{
    private readonly IApplicationDbContext dbContext;

    public SetSubscriberActiveCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(SetSubscriberActiveCommand request, CancellationToken cancellationToken)
    {
        var subscriber = await this.dbContext.RingSubscribers
            .FirstOrDefaultAsync(r => r.Id == request.Id, cancellationToken);

        if (subscriber is null)
        {
            return;
        }

        subscriber.IsActive = request.IsActive;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
