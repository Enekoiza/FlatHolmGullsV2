namespace Application.Features.Subscriptions;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

public sealed class UpdateMySubscriptionsCommandHandler : IRequestHandler<UpdateMySubscriptionsCommand>
{
    private readonly IApplicationDbContext dbContext;

    public UpdateMySubscriptionsCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(UpdateMySubscriptionsCommand request, CancellationToken cancellationToken)
    {
        var email = await MySubscriptionsQueryHandler.ResolveEmailAsync(this.dbContext, request.Token, cancellationToken);

        var ids = request.Updates.Select(u => u.Id).ToList();

        // Scoped to this token's own email — an id for a subscription belonging to a different
        // address is silently skipped rather than erroring, so a tampered request body can never
        // touch another person's preferences.
        var owned = await this.dbContext.RingSubscribers
            .Where(r => ids.Contains(r.Id) && r.Email == email)
            .ToListAsync(cancellationToken);

        // Built with a plain loop (last value wins) rather than ToDictionary: this endpoint is
        // anonymous and driven entirely by a client-supplied token URL, so a body with a
        // repeated id must never 500 (ToDictionary throws ArgumentException on a duplicate key).
        var desiredById = new Dictionary<int, bool>();
        foreach (var update in request.Updates)
        {
            desiredById[update.Id] = update.IsActive;
        }

        foreach (var subscriber in owned)
        {
            subscriber.IsActive = desiredById[subscriber.Id];
        }

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
