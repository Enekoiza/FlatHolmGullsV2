namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;
using Shared.Formatting;

public sealed record HistoryQuery(string UserId) : IRequest<IReadOnlyList<HistoryItem>>;

/// <param name="SentWithAccount">
/// False for a sighting sent without signing in, which only carries this account's email.
/// </param>
public sealed record HistoryItem(
    int SpotId,
    string Ring,
    string? BirdPublicId,
    string? Species,
    string Date,
    string Ts,
    string? PlaceName,
    bool IsAlive,
    bool SentWithAccount);

public sealed class HistoryQueryHandler : IRequestHandler<HistoryQuery, IReadOnlyList<HistoryItem>>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public HistoryQueryHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task<IReadOnlyList<HistoryItem>> Handle(HistoryQuery request, CancellationToken cancellationToken)
    {
        var email = await this.accounts.EmailOfAsync(request.UserId, cancellationToken);

        var rows = await (
            from s in this.dbContext.Spotlogs.AsNoTracking()
            where s.UserId == request.UserId || (s.UserId == null && s.Email == email)
            join b in this.dbContext.Birds.AsNoTracking() on s.MetalRing equals b.MetalRing into birds
            from b in birds.DefaultIfEmpty()
            orderby s.Ts descending, s.SpotId descending
            select new
            {
                s.SpotId,
                s.UserId,
                s.Email,
                s.Ts,
                s.PlaceName,
                s.IsAlive,
                s.MetalRing,
                BirdPublicId = b != null ? b.PublicId : null,
                BirdColour = b != null ? b.ColourRingColour : null,
                BirdCode = b != null ? b.ColourRingCode : null,
                Species = b != null ? b.Specie : null,
            })
            .ToListAsync(cancellationToken);

        return rows
            // The database compares without regard to accents, which would show one person
            // another's sightings.
            .Where(r => r.UserId is not null || EmailMatching.IsSameAddress(r.Email, email))
            .Select(r => new HistoryItem(
                r.SpotId,
                ColourRingCode.DisplayRing(r.BirdColour, r.BirdCode, r.MetalRing),
                r.BirdPublicId,
                r.Species,
                r.Ts.ToBritishDate(),
                r.Ts.ToString("O"),
                r.PlaceName,
                r.IsAlive,
                r.UserId is not null))
            .ToList();
    }
}

public static class EmailMatching
{
    public static bool IsSameAddress(string? left, string right) =>
        string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    public static async Task<string> EmailOfAsync(
        this IUserAccounts accounts, string userId, CancellationToken cancellationToken)
    {
        var account = await accounts.FindByIdAsync(userId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");
        return account.Email;
    }
}
