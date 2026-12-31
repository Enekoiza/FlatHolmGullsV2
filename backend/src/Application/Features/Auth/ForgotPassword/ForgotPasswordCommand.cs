namespace Application.Features.Auth.ForgotPassword;

using MediatR;

public sealed record ForgotPasswordCommand(string Email) : IRequest;
