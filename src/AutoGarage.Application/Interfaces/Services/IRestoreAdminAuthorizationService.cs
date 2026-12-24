namespace AutoGarage.Application.Interfaces.Services;

public interface IRestoreAdminAuthorizationService
{
    Task<bool> VerifyAdministratorAsync(
        long authenticatedUserId,
        string authenticatedUsername,
        string password,
        CancellationToken cancellationToken = default);
}