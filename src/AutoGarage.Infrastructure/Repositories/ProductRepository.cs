
using AutoGarage.Application.Interfaces.Repositories;
using AutoGarage.Domain.Entities;
using Dapper;
using System.Data;
using AutoGarage.Application.Interfaces.Data;

namespace AutoGarage.Infrastructure.Repositories;

public class ProductRepository : IProductRepository
{
    private readonly IDbConnectionFactory _connectionFactory;

    public ProductRepository(IDbConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    private const string SelectColumns = """
        p.ProductId, p.ProductCode, p.ProductName, p.PartName,
        p.CategoryId, c.CategoryName, p.Brand, p.Description,
        p.Unit, p.PurchasePrice, p.SellingPrice, p.VATApplicable,
        p.RestockLevel, p.MinimumStock, p.IsActive, p.IsDeleted,
        p.CreatedAt, p.CreatedBy, p.UpdatedAt, p.UpdatedBy,
        p.DeletedAt, p.DeletedBy
        """;

    public async Task<IReadOnlyList<Product>> GetAllAsync(
        string? search, long? categoryId, int page, int pageSize,
        bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        var sql = $"""
            SELECT {SelectColumns}
            FROM dbo.Products p
            INNER JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
            WHERE p.IsDeleted = @IsDeleted
              AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
              AND (
                    @Search IS NULL
                    OR p.ProductCode LIKE '%' + @Search + '%'
                    OR p.ProductName LIKE '%' + @Search + '%'
                    OR p.PartName LIKE '%' + @Search + '%'
                    OR p.Brand LIKE '%' + @Search + '%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.ProductBarcodes pb
                        WHERE pb.ProductId = p.ProductId
                          AND pb.Barcode LIKE '%' + @Search + '%'
                    )
              )
            ORDER BY p.ProductName, p.ProductId
            OFFSET @Offset ROWS FETCH NEXT @PageSize ROWS ONLY;
            """;

        var command = new CommandDefinition(
            sql,
            new
            {
                IsDeleted = includeDeleted,
                CategoryId = categoryId,
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim(),
                Offset = (page - 1) * pageSize,
                PageSize = pageSize
            },
            cancellationToken: cancellationToken);

        var products = (await connection.QueryAsync<Product>(command)).ToList();

        if (products.Count > 0)
        {
            var ids = products.Select(p => p.ProductId).ToArray();
            var barcodeCommand = new CommandDefinition(
                """
                SELECT ProductId, Barcode
                FROM dbo.ProductBarcodes
                WHERE ProductId IN @Ids
                ORDER BY IsPrimary DESC, ProductBarcodeId;
                """,
                new { Ids = ids },
                cancellationToken: cancellationToken);

            var barcodes = await connection.QueryAsync<(long ProductId, string Barcode)>(
                barcodeCommand);

            var lookup = barcodes
                .GroupBy(b => b.ProductId)
                .ToDictionary(g => g.Key, g => g.Select(b => b.Barcode).ToList());

            foreach (var product in products)
            {
                if (lookup.TryGetValue(product.ProductId, out var values))
                    product.Barcodes = values;
            }
        }

        return products;
    }

    public async Task<int> CountAsync(
        string? search, long? categoryId, bool includeDeleted = false,
        CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        var command = new CommandDefinition(
            """
            SELECT COUNT(*)
            FROM dbo.Products p
            WHERE p.IsDeleted = @IsDeleted
              AND (@CategoryId IS NULL OR p.CategoryId = @CategoryId)
              AND (
                    @Search IS NULL
                    OR p.ProductCode LIKE '%' + @Search + '%'
                    OR p.ProductName LIKE '%' + @Search + '%'
                    OR p.PartName LIKE '%' + @Search + '%'
                    OR p.Brand LIKE '%' + @Search + '%'
                    OR EXISTS (
                        SELECT 1 FROM dbo.ProductBarcodes pb
                        WHERE pb.ProductId = p.ProductId
                          AND pb.Barcode LIKE '%' + @Search + '%'
                    )
              );
            """,
            new
            {
                IsDeleted = includeDeleted,
                CategoryId = categoryId,
                Search = string.IsNullOrWhiteSpace(search) ? null : search.Trim()
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<int>(command);
    }

    public async Task<Product?> GetByIdAsync(
        long productId, CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        var product = await connection.QuerySingleOrDefaultAsync<Product>(
            new CommandDefinition(
                $"""
                SELECT {SelectColumns}
                FROM dbo.Products p
                INNER JOIN dbo.Categories c ON c.CategoryId = p.CategoryId
                WHERE p.ProductId = @ProductId;
                """,
                new { ProductId = productId },
                cancellationToken: cancellationToken));

        if (product is null)
            return null;

        var barcodeCommand = new CommandDefinition(
            """
            SELECT Barcode
            FROM dbo.ProductBarcodes
            WHERE ProductId = @ProductId
            ORDER BY IsPrimary DESC, ProductBarcodeId;
            """,
            new { ProductId = productId },
            cancellationToken: cancellationToken);

        product.Barcodes = (await connection.QueryAsync<string>(barcodeCommand)).ToList();
        return product;
    }

    public async Task<bool> ProductCodeExistsAsync(
        string productCode, long? excludeProductId = null,
        CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                """
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.Products
                    WHERE ProductCode = @ProductCode
                      AND (@ExcludeProductId IS NULL OR ProductId <> @ExcludeProductId)
                ) THEN 1 ELSE 0 END AS bit);
                """,
                new { ProductCode = productCode, ExcludeProductId = excludeProductId },
                cancellationToken: cancellationToken));
    }

    public async Task<bool> CategoryExistsAsync(
        long categoryId, CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        return await connection.ExecuteScalarAsync<bool>(
            new CommandDefinition(
                """
                SELECT CAST(CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.Categories
                    WHERE CategoryId = @CategoryId
                      AND IsDeleted = 0 AND IsActive = 1
                ) THEN 1 ELSE 0 END AS bit);
                """,
                new { CategoryId = categoryId },
                cancellationToken: cancellationToken));
    }

    public async Task<long> CreateAsync(
        Product product, CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();
        if (connection is not IDbConnection)
            throw new InvalidOperationException("Invalid database connection.");

        if (connection is System.Data.Common.DbConnection dbConnection)
            await dbConnection.OpenAsync(cancellationToken);
        else
            connection.Open();

        using var transaction = connection.BeginTransaction();

        try
        {
            var id = await connection.ExecuteScalarAsync<long>(
                new CommandDefinition(
                    """
                    INSERT INTO dbo.Products
                    (
                        ProductCode, ProductName, PartName, CategoryId,
                        Brand, Description, Unit, PurchasePrice, SellingPrice,
                        VATApplicable, RestockLevel, MinimumStock, IsActive,
                        IsDeleted, CreatedAt, CreatedBy
                    )
                    OUTPUT INSERTED.ProductId
                    VALUES
                    (
                        @ProductCode, @ProductName, @PartName, @CategoryId,
                        @Brand, @Description, @Unit, @PurchasePrice, @SellingPrice,
                        @VATApplicable, @RestockLevel, @MinimumStock, @IsActive,
                        0, SYSUTCDATETIME(), @CreatedBy
                    );
                    """,
                    product, transaction, cancellationToken: cancellationToken));

            await SaveBarcodesAsync(connection, transaction, id, product.Barcodes, cancellationToken);

            transaction.Commit();
            return id;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    public async Task<bool> UpdateAsync(
        Product product, CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        if (connection is System.Data.Common.DbConnection dbConnection)
            await dbConnection.OpenAsync(cancellationToken);
        else
            connection.Open();

        using var transaction = connection.BeginTransaction();

        try
        {
            var affected = await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    UPDATE dbo.Products
                    SET ProductCode = @ProductCode,
                        ProductName = @ProductName,
                        PartName = @PartName,
                        CategoryId = @CategoryId,
                        Brand = @Brand,
                        Description = @Description,
                        Unit = @Unit,
                        PurchasePrice = @PurchasePrice,
                        SellingPrice = @SellingPrice,
                        VATApplicable = @VATApplicable,
                        RestockLevel = @RestockLevel,
                        MinimumStock = @MinimumStock,
                        IsActive = @IsActive,
                        UpdatedAt = SYSUTCDATETIME(),
                        UpdatedBy = @UpdatedBy
                    WHERE ProductId = @ProductId AND IsDeleted = 0;
                    """,
                    product, transaction, cancellationToken: cancellationToken));

            if (affected == 0)
            {
                transaction.Rollback();
                return false;
            }

            await connection.ExecuteAsync(
                new CommandDefinition(
                    "DELETE FROM dbo.ProductBarcodes WHERE ProductId = @ProductId;",
                    new { product.ProductId }, transaction,
                    cancellationToken: cancellationToken));

            await SaveBarcodesAsync(connection, transaction, product.ProductId,
                product.Barcodes, cancellationToken);

            transaction.Commit();
            return true;
        }
        catch
        {
            transaction.Rollback();
            throw;
        }
    }

    private static async Task SaveBarcodesAsync(
        IDbConnection connection,
        IDbTransaction transaction,
        long productId,
        List<string> barcodes,
        CancellationToken cancellationToken)
    {
        var normalized = barcodes
            .Where(b => !string.IsNullOrWhiteSpace(b))
            .Select(b => b.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        for (var i = 0; i < normalized.Count; i++)
        {

            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
        INSERT INTO dbo.ProductBarcodes
            (ProductId, Barcode, IsPrimary, CreatedAt)
        VALUES
            (@ProductId, @Barcode, @IsPrimary, SYSUTCDATETIME());
        """,
                    new
                    {
                        ProductId = productId,
                        Barcode = normalized[i],
                        IsPrimary = i == 0
                    },
                    transaction,
                    cancellationToken: cancellationToken));
        }
    }

    public async Task<bool> SoftDeleteAsync(
        long productId, long? deletedBy = null,
        CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        var affected = await connection.ExecuteAsync(
            new CommandDefinition(
                """
                UPDATE dbo.Products
                SET IsDeleted = 1,
                    IsActive = 0,
                    DeletedAt = SYSUTCDATETIME(),
                    DeletedBy = @DeletedBy,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE ProductId = @ProductId AND IsDeleted = 0;
                """,
                new { ProductId = productId, DeletedBy = deletedBy },
                cancellationToken: cancellationToken));

        return affected > 0;
    }

    public async Task<bool> RestoreAsync(
        long productId, CancellationToken cancellationToken = default)
    {
        using var connection = _connectionFactory.CreateConnection();

        var affected = await connection.ExecuteAsync(
            new CommandDefinition(
                """
                UPDATE dbo.Products
                SET IsDeleted = 0,
                    IsActive = 1,
                    DeletedAt = NULL,
                    DeletedBy = NULL,
                    UpdatedAt = SYSUTCDATETIME()
                WHERE ProductId = @ProductId AND IsDeleted = 1;
                """,
                new { ProductId = productId },
                cancellationToken: cancellationToken));

        return affected > 0;
    }
}
