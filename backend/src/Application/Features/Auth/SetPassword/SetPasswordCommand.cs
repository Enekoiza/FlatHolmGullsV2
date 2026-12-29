namespace Application.Features.Auth.SetPassword;

using Application.Features.Auth.Login;
using MediatR;

public sealed record SetPasswordCommand(string Token, string Password) : IRequest<LoginResponse>;
