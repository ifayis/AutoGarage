using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using AutoGarage.Application.Interfaces.Security;
using AutoGarage.Domain.Entities;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;

namespace AutoGarage.Infrastructure.Security;

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly AdministratorScope _scope;

    public JwtTokenService(AdministratorScope scope) => _scope = scope;

    public string CreateToken(User user, out DateTime expiresAt)
    {
        if (!_scope.Allows(user))
            throw new UnauthorizedAccessException("Administrator identity required.");

        var now = DateTime.UtcNow;
        expiresAt = now.AddMinutes(_scope.Minutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, user.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.NameIdentifier, user.UserId.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.Username),
            new(ClaimTypes.Role, "Admin")
        };

        if (!string.IsNullOrWhiteSpace(user.Email))
        {
            claims.Add(new Claim(ClaimTypes.Email, user.Email));
        }

        var token = new JwtSecurityToken(
            issuer: _scope.Issuer,
            audience: _scope.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: _scope.Credentials());

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}