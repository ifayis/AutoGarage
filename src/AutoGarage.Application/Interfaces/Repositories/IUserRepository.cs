using AutoGarage.Domain.Entities;

namespace AutoGarage.Application.Interfaces.Repositories;

public interface IUserRepository
{
    Task<User?> GetByUsernameAsync(string username);

    Task UpdateLastLoginAsync(long userId, DateTime lastLoginAt);
}