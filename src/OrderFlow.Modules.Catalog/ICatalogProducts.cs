using System.Data;
using System.Data.Common;

namespace OrderFlow.Modules.Catalog;

public interface ICatalogProducts
{
    Task<bool> Exists(Guid id, DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken);
}

internal sealed class CatalogProducts : ICatalogProducts
{
    public async Task<bool> Exists(Guid id, DbConnection connection, DbTransaction? transaction, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "SELECT EXISTS (SELECT 1 FROM products WHERE id = @id)";
        var parameter = command.CreateParameter();
        parameter.ParameterName = "id";
        parameter.DbType = DbType.Guid;
        parameter.Value = id;
        command.Parameters.Add(parameter);
        return (bool)(await command.ExecuteScalarAsync(cancellationToken))!;
    }
}
