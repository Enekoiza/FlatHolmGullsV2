namespace Application.Features.Subscriptions;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed class MySubscriptionsQueryHandler : IRequestHandler<MySubscriptionsQuery, MySubscriptionsResponse>
{
    private readonly IApplicationDbContext dbContext;

    public MySubscriptionsQueryHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task<MySubscriptionsResponse> Handle(MySubscriptionsQuery request, CancellationToken cancellationToken)
    {
        var email = await ResolveEmailAsync(this.dbContext, request.Token, cancellationToken);

        var subscribers = await this.dbContext.RingSubscribers.AsNoTracking()
            .Where(r => r.Email == email)
            .OrderByDescending(r => r.CreatedTs)
            .ToListAsync(cancellationToken);

        var metalRings = subscribers.Select(r => r.MetalRing).Distinct().ToList();
        var birds = await this.dbContext.Birds.AsNoTracking()
            .Where(b => metalRings.Contains(b.MetalRing))
            .Select(b => new { b.MetalRing, b.PublicId, b.ColourRingColour, b.ColourRingCode })
            .ToListAsync(cancellationToken);
        var birdMap = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        // Never the metal ring — this endpoint is anonymous, reachable by anyone holding a
        // subscriber's preference-token link. Falls back to "Unknown gull #{id}" (not the metal
        // ring) when the subscribed bird can't be resolved at all — the id keeps two such rows
        // distinguishable so a subscriber can still tell which one to deactivate.
        var subscriptions = subscribers
            .Select(r =>
            {
                var bird = birdMap.GetValueOrDefault(r.MetalRing);
                var ring = bird is null
                    ? $"Unknown gull #{r.Id}"
                    : ColourRingCode.PublicDisplayRing(bird.ColourRingColour, bird.ColourRingCode, bird.PublicId);
                return new SubscriptionDto(r.Id, ring, r.IsActive);
            })
            .ToList();

        return new MySubscriptionsResponse(email, subscriptions);
    }

    internal static async Task<string> ResolveEmailAsync(
        IApplicationDbContext dbContext, string token, CancellationToken cancellationToken)
    {
        var email = await dbContext.EmailPreferenceTokens.AsNoTracking()
            .Where(t => t.Token == token)
            .Select(t => t.Email)
            .FirstOrDefaultAsync(cancellationToken);

        if (email is null)
        {
            throw new NotFoundException(
                ErrorCodes.PreferenceTokenNotFound, "We couldn't find any email preferences for that link.");
        }

        return email;
    }
}
