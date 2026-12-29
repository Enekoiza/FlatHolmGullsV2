namespace Application.Features.Auth.Login;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;

public sealed class LoginCommandHandler
    : IRequestHandler<LoginCommand, LoginResponse>
{
    private readonly IIdentityService identityService;
    private readonly SessionIssuer sessionIssuer;

    public LoginCommandHandler(IIdentityService identityService, SessionIssuer sessionIssuer)
    {
        this.identityService = identityService;
        this.sessionIssuer = sessionIssuer;
    }

    public async Task<LoginResponse> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var user = await this.identityService.ValidateCredentialsAsync(
            request.EmailOrUsername,
            request.Password,
            cancellationToken);

        if (user is null)
        {
            throw new InvalidCredentialsException("The username or password is incorrect.");
        }

        return await this.sessionIssuer.IssueAsync(user, cancellationToken, request.KeepSignedIn);
    }
}
