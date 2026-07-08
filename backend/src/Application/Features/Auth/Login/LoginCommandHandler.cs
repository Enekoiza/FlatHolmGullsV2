namespace Application.Features.Auth.Login;

using Application.Abstractions;
using Application.Common.Exceptions;
using MediatR;

public sealed class LoginCommandHandler
    : IRequestHandler<LoginCommand, LoginResponse>
{
    private readonly IIdentityService identityService;
    private readonly IJwtTokenGenerator tokenGenerator;

    public LoginCommandHandler(IIdentityService identityService, IJwtTokenGenerator tokenGenerator)
    {
        this.identityService = identityService;
        this.tokenGenerator = tokenGenerator;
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

        var token = this.tokenGenerator.Generate(user);
        return new(token.AccessToken, token.ExpiresAtUtc);
    }
}
