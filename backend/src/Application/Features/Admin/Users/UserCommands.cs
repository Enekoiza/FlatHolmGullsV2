namespace Application.Features.Admin.Users;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Account;
using Domain.Entities;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed record BanUserCommand(string UserId, string? Reason) : IRequest;

public sealed record UnbanUserCommand(string UserId) : IRequest;

public sealed record DeleteUserCommand(string UserId) : IRequest;

public sealed class BanUserCommandValidator : AbstractValidator<BanUserCommand>
{
    public BanUserCommandValidator()
    {
        RuleFor(x => x.Reason).MaximumLength(500).WithMessage("The reason must be 500 characters or fewer.");
    }
}

public sealed class BanUserCommandHandler : IRequestHandler<BanUserCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly IUserAccounts accounts;
    private readonly IDateTimeProvider clock;

    public BanUserCommandHandler(IApplicationDbContext dbContext, IUserAccounts accounts, IDateTimeProvider clock)
    {
        this.dbContext = dbContext;
        this.accounts = accounts;
        this.clock = clock;
    }

    public async Task Handle(BanUserCommand request, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.PublicProfileAsync(request.UserId, cancellationToken);
        profile.BannedTs ??= this.clock.UtcNow;
        profile.BanReason = string.IsNullOrWhiteSpace(request.Reason) ? null : request.Reason.Trim();
        await this.dbContext.SaveChangesAsync(cancellationToken);

        // So that lifting the ban does not bring an old session or password link back to life.
        await this.dbContext.AccountTokens
            .Where(t => t.UserId == request.UserId)
            .ExecuteDeleteAsync(cancellationToken);
        await this.accounts.EndSessionsAsync(request.UserId, cancellationToken);
    }
}

public sealed class UnbanUserCommandHandler : IRequestHandler<UnbanUserCommand>
{
    private readonly IApplicationDbContext dbContext;

    public UnbanUserCommandHandler(IApplicationDbContext dbContext)
    {
        this.dbContext = dbContext;
    }

    public async Task Handle(UnbanUserCommand request, CancellationToken cancellationToken)
    {
        var profile = await this.dbContext.PublicProfileAsync(request.UserId, cancellationToken);
        profile.BannedTs = null;
        profile.BanReason = null;
        await this.dbContext.SaveChangesAsync(cancellationToken);
    }
}

public sealed class DeleteUserCommandHandler : IRequestHandler<DeleteUserCommand>
{
    private readonly IApplicationDbContext dbContext;
    private readonly AccountDeleter deleter;

    public DeleteUserCommandHandler(IApplicationDbContext dbContext, AccountDeleter deleter)
    {
        this.dbContext = dbContext;
        this.deleter = deleter;
    }

    public async Task Handle(DeleteUserCommand request, CancellationToken cancellationToken)
    {
        await this.dbContext.PublicProfileAsync(request.UserId, cancellationToken);
        await this.deleter.DeleteAsync(request.UserId, cancellationToken);
    }
}

internal static class PublicProfiles
{
    // Only public accounts have a profile, so this is also what keeps the administrator out of reach.
    public static async Task<UserProfile> PublicProfileAsync(
        this IApplicationDbContext dbContext, string userId, CancellationToken cancellationToken) =>
        await dbContext.UserProfiles.SingleOrDefaultAsync(p => p.UserId == userId, cancellationToken)
        ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");
}
