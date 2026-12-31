namespace Application.Features.Auth;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Auth.Login;
using Microsoft.EntityFrameworkCore;

/// <summary>Turns a user whose identity has just been proved into a signed-in session.</summary>
public sealed class SessionIssuer
{
    public const string AdminRole = "admin";

    public const string UserRole = "user";

    private static readonly TimeSpan KeptSignedInLifetime = TimeSpan.FromDays(30);

    private readonly IApplicationDbContext dbContext;
    private readonly IJwtTokenGenerator tokenGenerator;
    private readonly IDateTimeProvider clock;

    public SessionIssuer(IApplicationDbContext dbContext, IJwtTokenGenerator tokenGenerator, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.tokenGenerator = tokenGenerator;
        this.clock = clock;
    }

    public async Task<LoginResponse> IssueAsync(
        AuthenticatedUser user, CancellationToken cancellationToken, bool keepSignedIn = false)
    {
        // The administrator has no profile.
        var profile = await this.dbContext.UserProfiles
            .SingleOrDefaultAsync(p => p.UserId == user.UserId, cancellationToken);
        if (profile?.BannedTs is not null)
        {
            throw new AccountBannedException("This account has been suspended.");
        }

        if (profile is not null)
        {
            profile.LastLoginTs = this.clock.UtcNow;
            await this.dbContext.SaveChangesAsync(cancellationToken);
        }

        var token = this.tokenGenerator.Generate(user, keepSignedIn && !user.IsAdmin ? KeptSignedInLifetime : null);
        return new(
            token.AccessToken,
            token.ExpiresAtUtc,
            user.IsAdmin ? AdminRole : UserRole,
            profile?.FirstName,
            profile?.Surname,
            user.Email);
    }
}
