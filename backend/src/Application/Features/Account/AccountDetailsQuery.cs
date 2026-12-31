namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed record AccountDetails(string FirstName, string Surname, string Email);

public sealed record AccountDetailsQuery(string UserId) : IRequest<AccountDetails>;

public sealed class AccountDetailsQueryHandler : IRequestHandler<AccountDetailsQuery, AccountDetails>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public AccountDetailsQueryHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task<AccountDetails> Handle(AccountDetailsQuery request, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.UserProfiles.AsNoTracking()
            .SingleOrDefaultAsync(p => p.UserId == request.UserId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");
        var email = await this.accounts.EmailOfAsync(request.UserId, cancellationToken);

        return new(profile.FirstName, profile.Surname, email);
    }
}
