using AutoGarage.Application.Features.Auth;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Security;
using AutoGarage.Application.Interfaces.Services;
using Org.BouncyCastle.Crypto.Generators;

namespace AutoGarage.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenService _jwtTokenService;

    public AuthService(
        IUserRepository userRepository,
        IJwtTokenService jwtTokenService)
    {
        _userRepository = userRepository;
        _jwtTokenService = jwtTokenService;
    }

    public async Task<LoginResponse?> LoginAsync(LoginRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Username) ||
            string.IsNullOrWhiteSpace(request.Password))
        {
            return null;
        }

        var username = request.Username.Trim();

        var user = await _userRepository.GetByUsernameAsync(username);

        if (user is null)
        {
            return null;
        }

        var passwordIsValid = BCrypt.Net.BCrypt.Verify(
            request.Password,
            user.PasswordHash);

        if (!passwordIsValid)
        {
            return null;
        }

        var now = DateTime.UtcNow;

        await _userRepository.UpdateLastLoginAsync(
            user.UserId,
            now);

        var token = _jwtTokenService.CreateToken(
            user,
            out var expiresAt);

        return new LoginResponse
        {
            AccessToken = token,
            ExpiresAt = expiresAt,
            Username = user.Username,
            DisplayName = user.DisplayName
        };
    }
}