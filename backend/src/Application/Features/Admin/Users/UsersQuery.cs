namespace Application.Features.Admin.Users;

using Application.Abstractions;
using Application.Features.Account;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Formatting;

public sealed record UsersQuery : IRequest<IReadOnlyList<UserDto>>;

/// <param name="Status">"unconfirmed", "active" or "banned".</param>
/// <param name="SightingCount">Sightings sent with the account.</param>
public sealed record UserDto(
    string Id,
    string FirstName,
    string Surname,
    string Email,
    DateTime RegisteredAtUtc,
    DateTime? LastLoginAtUtc,
    string Status,
    string? BanReason,
    int SightingCount,
    IReadOnlyList<FollowedBirdDto> FollowedBirds);

public sealed record FollowedBirdDto(string Ring, string? BirdPublicId);

public sealed class UsersQueryHandler : IRequestHandler<UsersQuery, IReadOnlyList<UserDto>>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public UsersQueryHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task<IReadOnlyList<UserDto>> Handle(UsersQuery request, CancellationToken cancellationToken)
    {
        var profiles = await this.dbContext.UserProfiles.AsNoTracking()
            .OrderByDescending(p => p.RegisteredTs)
            .ToListAsync(cancellationToken);
        var userIds = profiles.Select(p => p.UserId).ToList();
        var accountsById = (await this.accounts.ListAsync(userIds, cancellationToken)).ToDictionary(a => a.UserId);

        var sightingCounts = await this.dbContext.Spotlogs
            .Where(s => s.UserId != null)
            .GroupBy(s => s.UserId!)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.UserId, g => g.Count, cancellationToken);

        var emails = accountsById.Values.Select(a => a.Email).ToList();
        var followed = await (
            from r in this.dbContext.RingSubscribers.AsNoTracking()
            where r.IsActive && emails.Contains(r.Email)
            join b in this.dbContext.Birds.AsNoTracking() on r.MetalRing equals b.MetalRing into birds
            from b in birds.DefaultIfEmpty()
            orderby r.MetalRing
            select new
            {
                r.Email,
                r.MetalRing,
                BirdPublicId = b != null ? b.PublicId : null,
                BirdColour = b != null ? b.ColourRingColour : null,
                BirdCode = b != null ? b.ColourRingCode : null,
            })
            .ToListAsync(cancellationToken);

        return profiles
            .Where(p => accountsById.ContainsKey(p.UserId))
            .Select(p =>
            {
                var account = accountsById[p.UserId];
                return new UserDto(
                    p.UserId,
                    p.FirstName,
                    p.Surname,
                    account.Email,
                    DateTime.SpecifyKind(p.RegisteredTs, DateTimeKind.Utc),
                    p.LastLoginTs is { } lastLogin ? DateTime.SpecifyKind(lastLogin, DateTimeKind.Utc) : null,
                    p.BannedTs is not null ? "banned" : account.IsConfirmed ? "active" : "unconfirmed",
                    p.BanReason,
                    sightingCounts.GetValueOrDefault(p.UserId),
                    followed
                        .Where(f => EmailMatching.IsSameAddress(f.Email, account.Email))
                        .Select(f => new FollowedBirdDto(
                            ColourRingCode.DisplayRing(f.BirdColour, f.BirdCode, f.MetalRing), f.BirdPublicId))
                        .ToList());
            })
            .ToList();
    }
}
