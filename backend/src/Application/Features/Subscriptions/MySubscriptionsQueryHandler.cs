namespace Application.Features.Subscriptions;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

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
            .Select(b => new { b.MetalRing, b.ColourRingColour, b.ColourRingCode })
            .ToListAsync(cancellationToken);
        var birdMap = birds.ToDictionary(b => b.MetalRing, StringComparer.OrdinalIgnoreCase);

        var subscriptions = subscribers
            .Select(r =>
            {
                var ring = r.MetalRing;
                if (birdMap.TryGetValue(r.MetalRing, out var bird))
                {
                    var colour = string.Join(" ", new[] { bird.ColourRingColour, bird.ColourRingCode }
                        .Where(part => !string.IsNullOrWhiteSpace(part)));
                    if (!string.IsNullOrWhiteSpace(colour))
                    {
                        ring = colour;
                    }
                }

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
