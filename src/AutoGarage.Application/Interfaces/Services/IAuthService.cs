using AutoGarage.Application.Features.Auth;

namespace AutoGarage.Application.Interfaces.Services;

public interface IAuthService
{
    Task<LoginResponse?> LoginAsync(LoginRequest request);
}