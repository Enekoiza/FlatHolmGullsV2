namespace Application.Features.Auth.Register;

using Application.Abstractions;
using Domain.Entities;
using MediatR;
using Microsoft.EntityFrameworkCore;

/// <summary>
/// Answers the same way whether or not the address is taken, so the form cannot be used to find
/// out who has an account.
/// </summary>
public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand>
{
    private static readonly TimeSpan UnconfirmedLifetime = TimeSpan.FromDays(30);

    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;
    private readonly PasswordLinkSender linkSender;
    private readonly IDateTimeProvider clock;

    public RegisterCommandHandler(
        IApplicationDbContext dbContext, IUserAccounts accounts, PasswordLinkSender linkSender, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
        this.linkSender = linkSender;
        this.clock = clock;
    }

    public async Task Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        await this.PurgeUnconfirmedAsync(cancellationToken);

        var email = request.Email.Trim();
        if (this.accounts.IsReservedEmail(email))
        {
            return;
        }

        var account = await this.accounts.FindByEmailAsync(email, cancellationToken);
        if (account is null)
        {
            account = await this.accounts.CreateUnconfirmedAsync(email, cancellationToken);
            if (account is null)
            {
                return;
            }

            this.dbContext.UserProfiles.Add(new UserProfile
            {
                UserId = account.UserId,
                FirstName = request.FirstName.Trim(),
                Surname = request.Surname.Trim(),
                RegisteredTs = this.clock.UtcNow,
            });
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        await this.linkSender.SendAsync(account, cancellationToken);
    }

    // A confirmed account always has a password, so an old profile without one was never confirmed.
    private async Task PurgeUnconfirmedAsync(CancellationToken cancellationToken)
    {
        var cutoff = this.clock.UtcNow - UnconfirmedLifetime;
        var stale = await this.dbContext.UserProfiles.AsNoTracking()
            .Where(p => p.RegisteredTs < cutoff && p.LastLoginTs == null && p.BannedTs == null)
            .Select(p => p.UserId)
            .ToListAsync(cancellationToken);

        foreach (var userId in stale)
        {
            await this.accounts.DeleteUnconfirmedAsync(userId, cancellationToken);
        }
    }
}
