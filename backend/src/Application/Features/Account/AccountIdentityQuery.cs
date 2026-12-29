namespace Application.Features.Account;

using Application.Abstractions;
using MediatR;
using Microsoft.EntityFrameworkCore;

/// <summary>Who a signed-in user's sightings are from. Null for an account without a profile.</summary>
public sealed record AccountIdentityQuery(string UserId) : IRequest<AccountIdentity?>;

public sealed record AccountIdentity(string UserId, string FullName, string Email);

public sealed class AccountIdentityQueryHandler : IRequestHandler<AccountIdentityQuery, AccountIdentity?>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public AccountIdentityQueryHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task<AccountIdentity?> Handle(AccountIdentityQuery request, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.UserProfiles.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == request.UserId, cancellationToken);
        var account = await this.accounts.FindByIdAsync(request.UserId, cancellationToken);

        return profile is null || account is null ? null : new(account.UserId, profile.FullName, account.Email);
    }
}
