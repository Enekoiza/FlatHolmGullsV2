namespace Application.Features.Auth.ForgotPassword;

using Application.Abstractions;
using MediatR;

/// <summary>Silent when there is no account, so the form cannot be used to find one.</summary>
public sealed class ForgotPasswordCommandHandler : IRequestHandler<ForgotPasswordCommand>
{
    private readonly IUserAccounts accounts;
    private readonly PasswordLinkSender linkSender;

    public ForgotPasswordCommandHandler(IUserAccounts accounts, PasswordLinkSender linkSender)
    {
        this.accounts = accounts;
        this.linkSender = linkSender;
    }

    public async Task Handle(ForgotPasswordCommand request, CancellationToken cancellationToken)
    {
        var account = await this.accounts.FindByEmailAsync(request.Email.Trim(), cancellationToken);
        if (account is not null)
        {
            await this.linkSender.SendAsync(account, cancellationToken);
        }
    }
}
