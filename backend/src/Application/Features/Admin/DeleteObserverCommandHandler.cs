namespace Application.Features.Admin;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteObserverCommandHandler : IRequestHandler<DeleteObserverCommand>
{
    private readonly IApplicationDbContext dbContext;

    public DeleteObserverCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(DeleteObserverCommand request, CancellationToken cancellationToken)
    {
        var contacts = await this.dbContext.EmailContacts
            .Where(e => e.Address == request.Email)
            .ToListAsync(cancellationToken);

        if (contacts.Count == 0)
        {
            throw new NotFoundException(ErrorCodes.ObserverNotFound, "We couldn't find an observer with that email.");
        }

        this.dbContext.EmailContacts.RemoveRange(contacts);

        // Deleting only the contact row left the address live everywhere else: still on every
        // past sighting, still receiving new-sighting emails via RingSubscribers (which is keyed
        // on email, not on EmailContacts). "Remove observer" must mean the address stops
        // appearing and stops being mailed, not just stops showing a name in the admin list.
        var subscriptions = await this.dbContext.RingSubscribers
            .Where(r => r.Email == request.Email)
            .ToListAsync(cancellationToken);
        this.dbContext.RingSubscribers.RemoveRange(subscriptions);

        var spotlogs = await this.dbContext.Spotlogs
            .Where(s => s.Email == request.Email)
            .ToListAsync(cancellationToken);
        foreach (var spotlog in spotlogs)
        {
            spotlog.Email = null;
        }

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
