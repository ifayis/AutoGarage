using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Security;

public interface IJwtTokenService
{
    string CreateToken(User user, out DateTime expiresAt);
}