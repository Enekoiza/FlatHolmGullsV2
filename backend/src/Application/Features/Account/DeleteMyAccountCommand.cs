namespace Application.Features.Account;

using Application.Abstractions;
using MediatR;

public sealed record DeleteMyAccountCommand(string UserId, string Password) : IRequest;

public sealed class DeleteMyAccountCommandHandler : IRequestHandler<DeleteMyAccountCommand>
{
    private readonly IUserAccounts accounts;
    private readonly AccountDeleter deleter;

    public DeleteMyAccountCommandHandler(IUserAccounts accounts, AccountDeleter deleter)
    {
        this.accounts = accounts;
        this.deleter = deleter;
    }

    public async Task Handle(DeleteMyAccountCommand request, CancellationToken cancellationToken)
    {
        await this.accounts.RequirePasswordAsync(request.UserId, request.Password, cancellationToken);
        await this.deleter.DeleteAsync(request.UserId, cancellationToken);
    }
}
