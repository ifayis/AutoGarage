using AutoGarage.Application.Features.Auth;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Security;
using AutoGarage.Application.Interfaces.Services;
using AutoGarage.Infrastructure.Security;

namespace AutoGarage.Infrastructure.Services;

public sealed class AuthService : IAuthService
{
    private readonly IUserRepository _userRepository;
    private readonly IJwtTokenService _jwtTokenService;

    private readonly AdministratorScope _administrator;

    public AuthService(
        IUserRepository userRepository,
        IJwtTokenService jwtTokenService,
        AdministratorScope administrator)
    {
        _administrator = administrator;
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

        if (!passwordIsValid || !_administrator.Allows(user))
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
            DisplayName = user.DisplayName == "AutoGarage Administrator" ? "Car Care Administrator" : user.DisplayName
        };
    }
}