namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Auth;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed record UpdateAccountCommand(string UserId, string FirstName, string Surname) : IRequest<AccountDetails>;

public sealed class UpdateAccountCommandValidator : AbstractValidator<UpdateAccountCommand>
{
    public UpdateAccountCommandValidator()
    {
        RuleFor(x => x.FirstName).PersonName("Please enter your first name.");
        RuleFor(x => x.Surname).PersonName("Please enter your surname.");
    }
}

public sealed class UpdateAccountCommandHandler : IRequestHandler<UpdateAccountCommand, AccountDetails>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public UpdateAccountCommandHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task<AccountDetails> Handle(UpdateAccountCommand request, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.UserProfiles
            .SingleOrDefaultAsync(p => p.UserId == request.UserId, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");
        var email = await this.accounts.EmailOfAsync(request.UserId, cancellationToken);

        profile.FirstName = request.FirstName.Trim();
        profile.Surname = request.Surname.Trim();

        // The name shown beside this address on sightings follows the account.
        var contacts = await this.dbContext.EmailContacts
            .Where(e => e.Address == email)
            .ToListAsync(cancellationToken);
        foreach (var contact in contacts.Where(c => EmailMatching.IsSameAddress(c.Address, email)))
        {
            contact.Name = profile.FullName;
        }

        await this.dbContext.SaveChangesAsync(cancellationToken);
        return new(profile.FirstName, profile.Surname, email);
    }
}
