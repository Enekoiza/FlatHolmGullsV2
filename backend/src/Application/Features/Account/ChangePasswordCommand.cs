namespace Application.Features.Account;

using Application.Abstractions;
using Application.Common.Exceptions;
using Application.Features.Auth;
using Application.Features.Auth.Login;
using FluentValidation;
using MediatR;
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

    public ChangePasswordCommandHandler(IUserAccounts accounts, SessionIssuer sessionIssuer)
    {
        this.accounts = accounts;
        this.sessionIssuer = sessionIssuer;
    }

    public async Task<LoginResponse> Handle(ChangePasswordCommand request, CancellationToken cancellationToken)
    {
        await this.accounts.RequirePasswordAsync(request.UserId, request.CurrentPassword, cancellationToken);

        var user = await this.accounts.SetPasswordAsync(request.UserId, request.NewPassword, cancellationToken)
            ?? throw new NotFoundException(ErrorCodes.AccountNotFound, "We couldn't find that account.");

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
