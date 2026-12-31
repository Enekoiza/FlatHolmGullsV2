namespace Application.Features.Auth.Register;

using MediatR;

public sealed record RegisterCommand(string FirstName, string Surname, string Email) : IRequest;
