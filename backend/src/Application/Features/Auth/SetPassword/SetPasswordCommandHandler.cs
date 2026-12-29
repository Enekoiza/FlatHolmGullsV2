namespace Application.Features.Auth.SetPassword;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Auth.Login;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed class SetPasswordCommandHandler : IRequestHandler<SetPasswordCommand, LoginResponse>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;
    private readonly SessionIssuer sessionIssuer;
    private readonly IDateTimeProvider clock;

    public SetPasswordCommandHandler(
        IApplicationDbContext dbContext, IUserAccounts accounts, SessionIssuer sessionIssuer, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
        this.sessionIssuer = sessionIssuer;
        this.clock = clock;
    }

    public async Task<LoginResponse> Handle(SetPasswordCommand request, CancellationToken cancellationToken)
    {
        var hash = PasswordLinkSender.Hash(request.Token);
        var now = this.clock.UtcNow;
        var userId = await this.dbContext.AccountTokens.AsNoTracking()
            .Where(t => t.TokenHash == hash && t.ExpiresTs > now)
            .Select(t => t.UserId)
            .SingleOrDefaultAsync(cancellationToken);

        // Deleting is what spends the link: of two requests carrying it, only one deletes a row.
        if (userId is null
            || await this.dbContext.UserProfiles.AnyAsync(p => p.UserId == userId && p.BannedTs != null, cancellationToken)
            || await this.dbContext.AccountTokens.Where(t => t.TokenHash == hash).ExecuteDeleteAsync(cancellationToken) == 0)
        {
            throw InvalidLink();
        }

        var user = await this.accounts.SetPasswordAsync(userId, request.Password, cancellationToken)
            ?? throw InvalidLink();

        return await this.sessionIssuer.IssueAsync(user, cancellationToken);
    }

    private static BadRequestException InvalidLink() =>
        new(ErrorCodes.InvalidToken, "This link is no longer valid. Please ask for a new one.");
}
