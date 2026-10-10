using System.Data;

namespace AutoGarage.Application.Interfaces.Data;

public interface IDbConnectionFactory
{
    IDbConnection CreateConnection();
}