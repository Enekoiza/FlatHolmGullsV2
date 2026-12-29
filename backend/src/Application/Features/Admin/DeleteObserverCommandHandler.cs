namespace Application.Features.Admin;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class DeleteObserverCommandHandler : IRequestHandler<DeleteObserverCommand>
{
    private readonly IApplicationDbContext dbContext;

    private readonly IUserAccounts accounts;

    public DeleteObserverCommandHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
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

        // Removing them here would leave the account in place, still receiving and recording.
        if (await this.accounts.FindByEmailAsync(request.Email, cancellationToken) is { IsAdmin: false })
        {
            throw new ConflictException(
                ErrorCodes.ObserverHasAccount, "This observer has an account. Delete it from the Users page instead.");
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

        // Same reasoning as RingSubscribers above: an orphaned preference token left behind
        // would still work (the /unsubscribe/{token} page has no notion of "this observer was
        // removed"), and if this address is ever re-subscribed later, EnsurePreferenceTokenAsync
        // would silently reuse the stale token rather than issuing a fresh one for what is, as
        // far as this admin action is concerned, meant to be a clean slate.
        var preferenceTokens = await this.dbContext.EmailPreferenceTokens
            .Where(t => t.Email == request.Email)
            .ToListAsync(cancellationToken);
        this.dbContext.EmailPreferenceTokens.RemoveRange(preferenceTokens);

        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
