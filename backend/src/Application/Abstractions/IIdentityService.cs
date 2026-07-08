namespace Application.Abstractions;

public interface IIdentityService
{
    Task<AuthenticatedUser?> ValidateCredentialsAsync(
        string emailOrUsername,
        string password,
        CancellationToken cancellationToken);
}
