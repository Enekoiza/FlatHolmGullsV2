namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Auth;
using Application.Features.Auth.Login;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Shared.Errors;

public sealed record ChangePasswordCommand(string UserId, string CurrentPassword, string NewPassword, bool KeepSignedIn)
    : IRequest<LoginResponse>;

public sealed class ChangePasswordCommandValidator : AbstractValidator<ChangePasswordCommand>
{
    public ChangePasswordCommandValidator()
    {
        RuleFor(x => x.CurrentPassword).NotEmpty().WithMessage("Please enter your current password.");
        RuleFor(x => x.NewPassword).NewPassword();
    }
}

public sealed class ChangePasswordCommandHandler : IRequestHandler<ChangePasswordCommand, LoginResponse>
{
    private readonly IUserAccounts accounts;
    private readonly SessionIssuer sessionIssuer;

    private readonly IApplicationDbContext dbContext;

    public ChangePasswordCommandHandler(
        IUserAccounts accounts, SessionIssuer sessionIssuer, IApplicationDbContext dbContext)
    {
        this.accounts = accounts;
        this.sessionIssuer = sessionIssuer;
        this.dbContext = dbContext;
    }

    public async Task<LoginResponse> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        await this.accounts.RequirePasswordAsync(request.UserId, request.CurrentPassword, cancellationToken);

        var user = await this.accounts.SetPasswordAsync(request.UserId, request.NewPassword, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");

        // Not cancellable: the password has already changed, and an older link must not outlive it.
        await this.dbContext.AccountTokens
            .Where(t => t.UserId == request.UserId)
            .ExecuteDeleteAsync(CancellationToken.None);

        return await this.sessionIssuer.IssueAsync(user, cancellationToken, request.KeepSignedIn);
    }
}

public static class PasswordConfirmation
{
    // A 400 rather than a 401: the session is fine, and the client must not sign the user out.
    public static async Task RequirePasswordAsync(
        this IUserAccounts accounts, string userId, string password, CancellationToken cancellationToken)
    {
        if (!await accounts.CheckPasswordAsync(userId, password, cancellationToken))
        {
            throw new BadRequestException(ErrorCodes.WrongPassword, "That password is not correct.");
        }
    }
}
