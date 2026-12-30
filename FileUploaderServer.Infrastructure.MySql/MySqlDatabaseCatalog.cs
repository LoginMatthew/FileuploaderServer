using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.MySql;

public sealed class MySqlDatabaseCatalog(AppDbContext db, IDatabaseErrors errors) : IDatabaseCatalog
{
    public async Task<IReadOnlySet<string>> TableNamesAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.Database.OpenConnectionAsync(cancellationToken);
            await using var command = db.Database.GetDbConnection().CreateCommand();
            command.CommandText = "SELECT TABLE_NAME FROM INFORMATION_SCHEMA.TABLES WHERE TABLE_SCHEMA = DATABASE()";
            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            while (await reader.ReadAsync(cancellationToken))
                names.Add(reader.GetString(0));

            return names;
        }
        catch (Exception exception) when (errors.IsMissingDatabase(exception))
        {
            return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        }
        finally
        {
            await db.Database.CloseConnectionAsync();
        }
    }
}
