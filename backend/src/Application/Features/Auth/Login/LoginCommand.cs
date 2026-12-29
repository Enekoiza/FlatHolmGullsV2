namespace Application.Features.Auth.Login;

using MediatR;

public sealed record LoginCommand(string EmailOrUsername, string Password, bool KeepSignedIn = false) : IRequest<LoginResponse>;
