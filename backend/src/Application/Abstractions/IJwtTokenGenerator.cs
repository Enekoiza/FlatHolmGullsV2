namespace Application.Abstractions;

public interface IJwtTokenGenerator
{
    JwtToken Generate(AuthenticatedUser user);
}
