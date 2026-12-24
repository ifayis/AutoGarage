using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Application.Interfaces.Services;
using Microsoft.Extensions.Configuration;

namespace AutoGarage.Infrastructure.Backups.Restore;

public sealed class RestoreAdminAuthorizationService
    : IRestoreAdminAuthorizationService
{
    private readonly IUserRepository _userRepository;
    private readonly IConfiguration _configuration;

    public RestoreAdminAuthorizationService(
        IUserRepository userRepository,
        IConfiguration configuration)
    {
        _userRepository = userRepository
            ?? throw new ArgumentNullException(
                nameof(userRepository));

        _configuration = configuration
            ?? throw new ArgumentNullException(
                nameof(configuration));
    }

    public async Task<bool> VerifyAdministratorAsync(
        long authenticatedUserId,
        string authenticatedUsername,
        string password,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        if (authenticatedUserId <= 0 ||
            string.IsNullOrWhiteSpace(authenticatedUsername) ||
            string.IsNullOrWhiteSpace(password))
        {
            return false;
        }

        var configuredAdminId =
            _configuration["RestoreAuthorization:AdminUserId"];

        if (!long.TryParse(
                configuredAdminId,
                out var administratorId) ||
            administratorId <= 0)
        {
            throw new InvalidOperationException(
                "Restore administrator identity " +
                "has not been configured.");
        }

        if (authenticatedUserId != administratorId)
        {
            return false;
        }

        var administrator =
            await _userRepository.GetByUsernameAsync(
                authenticatedUsername.Trim());

        cancellationToken.ThrowIfCancellationRequested();

        if (administrator is null ||
            administrator.UserId != administratorId ||
            administrator.UserId != authenticatedUserId ||
            !administrator.IsActive ||
            administrator.IsDeleted ||
            string.IsNullOrWhiteSpace(
                administrator.PasswordHash))
        {
            return false;
        }

        var passwordValid = BCrypt.Net.BCrypt.Verify(
            password,
            administrator.PasswordHash);

        cancellationToken.ThrowIfCancellationRequested();

        return passwordValid;
    }
}