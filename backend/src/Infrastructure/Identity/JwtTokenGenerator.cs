namespace Infrastructure.Identity;

using System.Security.Claims;
using System.Text;
using Application.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

public sealed class JwtTokenGenerator : IJwtTokenGenerator
{
    private readonly JwtOptions options;
    private readonly IDateTimeProvider clock;

    public JwtTokenGenerator(IOptions<JwtOptions> options, IDateTimeProvider clock)
    {
        this.options = options.Value;
        this.clock = clock;
    }

    public JwtToken Generate(AuthenticatedUser user, TimeSpan? lifetime = null)
    {
        var now = this.clock.UtcNow;
        var expires = now + (lifetime ?? TimeSpan.FromMinutes(this.options.ExpiryMinutes));

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.UserName),
            new(AuthenticatedUser.SessionClaim, AuthenticatedUser.SessionKey(user.SecurityStamp)),
        };

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, user.Email));
        }

        claims.AddRange(user.Roles.Select(role => new Claim(ClaimTypes.Role, role)));

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(this.options.SigningKey));
        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = this.options.Issuer,
            Audience = this.options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256),
        };

        var token = new JsonWebTokenHandler().CreateToken(descriptor);
        return new(token, expires);
    }
}
