
using AutoGarage.Application.Interfaces.Data;
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using Dapper;

namespace AutoGarage.Infrastructure.Repositories;

public sealed class CategoryRepository : ICategoryRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public CategoryRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    public async Task<IReadOnlyList<Category>> GetAllAsync(
        string? search,
        int page,
        int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                CategoryId,
                CategoryName,
                Description,
                IsActive,
                CreatedAt,
                CreatedBy,
                UpdatedAt,
                UpdatedBy,
                IsDeleted,
                DeletedAt,
                DeletedBy
            FROM dbo.Categories
            WHERE IsDeleted = @IsDeleted
              AND (
                    @Search IS NULL
                    OR CategoryName LIKE @SearchPattern
                    OR Description LIKE @SearchPattern
                  )
            ORDER BY CategoryName ASC, CategoryId ASC
            OFFSET @Offset ROWS
            FETCH NEXT @PageSize ROWS ONLY;
            """;

        var parameters = new
        {
            IsDeleted = includeDeleted,
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            SearchPattern = $"%{search?.Trim()}%",
            Offset = (page - 1) * pageSize,
            PageSize = pageSize
        };

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, parameters, cancellationToken: cancellationToken);

        var results = await connection.QueryAsync<Category>(command);

        return results.AsList();
    }

    public async Task<int> CountAsync(
        string? search,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT COUNT(1)
            FROM dbo.Categories
            WHERE IsDeleted = @IsDeleted
              AND (
                    @Search IS NULL
                    OR CategoryName LIKE @SearchPattern
                    OR Description LIKE @SearchPattern
                  );
            """;

        var parameters = new
        {
            IsDeleted = includeDeleted,
            Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
            SearchPattern = $"%{search?.Trim()}%"
        };

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, parameters, cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task<Category?> GetByIdAsync(
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT
                CategoryId,
                CategoryName,
                Description,
                IsActive,
                CreatedAt,
                CreatedBy,
                UpdatedAt,
                UpdatedBy,
                IsDeleted,
                DeletedAt,
                DeletedBy
            FROM dbo.Categories
            WHERE CategoryId = @CategoryId
              AND IsDeleted = 0;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, new { CategoryId = categoryId },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Category>(command);
    }

    public async Task<bool> ExistsByNameAsync(
        string categoryName,
        long? excludeCategoryId = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.Categories
                WHERE CategoryName = @CategoryName
                  AND (@ExcludeCategoryId IS NULL
                       OR CategoryId <> @ExcludeCategoryId)
            )
            THEN 1 ELSE 0 END;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            new
            {
                CategoryName = categoryName.Trim(),
                ExcludeCategoryId = excludeCategoryId
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(command);
    }

    public async Task<long> CreateAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            INSERT INTO dbo.Categories
                (CategoryName, Description, IsActive, CreatedBy)
            OUTPUT INSERTED.CategoryId
            VALUES
                (@CategoryName, @Description, @IsActive, @CreatedBy);
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, category, cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<long>(command);
    }

    public async Task<bool> UpdateAsync(
        Category category,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Categories
            SET CategoryName = @CategoryName,
                Description = @Description,
                IsActive = @IsActive,
                UpdatedAt = SYSUTCDATETIME(),
                UpdatedBy = @UpdatedBy
            WHERE CategoryId = @CategoryId
              AND IsDeleted = 0;

            SELECT @@ROWCOUNT;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, category, cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command) > 0;
    }

    public async Task<bool> SoftDeleteAsync(
        long categoryId,
        long? deletedBy = null,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Categories
            SET IsDeleted = 1,
                IsActive = 0,
                DeletedAt = SYSUTCDATETIME(),
                DeletedBy = @DeletedBy
            WHERE CategoryId = @CategoryId
              AND IsDeleted = 0;

            SELECT @@ROWCOUNT;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql,
            new { CategoryId = categoryId, DeletedBy = deletedBy },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command) > 0;
    }

    public async Task<bool> RestoreAsync(
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            UPDATE dbo.Categories
            SET IsDeleted = 0,
                IsActive = 1,
                DeletedAt = NULL,
                DeletedBy = NULL,
                UpdatedAt = SYSUTCDATETIME()
            WHERE CategoryId = @CategoryId
              AND IsDeleted = 1;

            SELECT @@ROWCOUNT;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, new { CategoryId = categoryId },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command) > 0;
    }

    public async Task<bool> HasProductsAsync(
        long categoryId,
        CancellationToken cancellationToken = default)
    {
        const string sql = """
            SELECT CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.Products
                WHERE CategoryId = @CategoryId
            )
            THEN 1 ELSE 0 END;
            """;

        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            sql, new { CategoryId = categoryId },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<bool>(command);
    }
}
