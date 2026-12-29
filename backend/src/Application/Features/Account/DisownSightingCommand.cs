namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed record DisownSightingCommand(string UserId, int SpotId) : IRequest;

public sealed class DisownSightingCommandHandler : IRequestHandler<DisownSightingCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;

    public DisownSightingCommandHandler(IApplicationDbContext dbContext, IUserAccounts accounts)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
    }

    public async Task Handle(DisownSightingCommand request, CancellationToken cancellationToken)
    {
        var email = await this.accounts.EmailOfAsync(request.UserId, cancellationToken);
        var spotlog = await this.dbContext.Spotlogs
            .SingleOrDefaultAsync(s => s.SpotId == request.SpotId && s.UserId == null, cancellationToken);

        if (spotlog is null || !EmailMatching.IsSameAddress(spotlog.Email, email))
        {
            throw new NotFoundException(ErrorCodes.SpotlogNotFound, "We couldn't find that sighting.");
        }

        spotlog.Email = null;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}
