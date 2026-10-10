using System.Data;
using AutoGarage.Application.Interfaces.Data;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace AutoGarage.Infrastructure.Data;

public sealed class SqlConnectionFactory : IDbConnectionFactory
{
    private readonly string _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString =
            configuration.GetConnectionString("AutoGarageDb")
            ?? throw new InvalidOperationException(
                "Connection string 'AutoGarageDb' was not configured.");
    }

    public IDbConnection CreateConnection()
    {
        return new SqlConnection(_connectionString);
    }
}