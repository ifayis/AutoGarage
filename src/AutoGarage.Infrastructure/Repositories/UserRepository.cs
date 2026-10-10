using AutoGarage.Application.Interfaces.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using Dapper;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class UserRepository : IUserRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public UserRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<User?> GetByUsernameAsync(string username)
    {
        const string sql = """
            SELECT
                UserId,
                Username,
                PasswordHash,
                DisplayName,
                Email,
                IsActive,
                LastLoginAt,
                CreatedAt,
                UpdatedAt,
                IsDeleted,
                DeletedAt
            FROM dbo.Users
            WHERE Username = @Username
              AND IsActive = 1
              AND IsDeleted = 0;
            """;

        using var connection = _connectionFactory.CreateConnection();

        return await connection.QuerySingleOrDefaultAsync<User>(
            sql,
            new { Username = username });
    }

    public async Task UpdateLastLoginAsync(
        long userId,
        DateTime lastLoginAt)
    {
        const string sql = """
            UPDATE dbo.Users
            SET LastLoginAt = @LastLoginAt,
                UpdatedAt = SYSUTCDATETIME()
            WHERE UserId = @UserId
              AND IsActive = 1
              AND IsDeleted = 0;
            """;

        using var connection = _connectionFactory.CreateConnection();

        await connection.ExecuteAsync(
            sql,
            new
            {
                UserId = userId,
                LastLoginAt = lastLoginAt
            });
    }
}