using FileUploaderServer.Application.Persistence;
using MySqlConnector;

namespace FileUploaderServer.Infrastructure.MySql;

public sealed class MySqlDatabaseErrors : IDatabaseErrors
{
    private static int? Number(Exception exception) => (exception.GetBaseException() as MySqlException)?.Number;
    public bool IsUniqueViolation(Exception exception) => Number(exception) == 1062;
    public bool IsMissingSchema(Exception exception) => Number(exception) is 1054 or 1146;
    public bool IsMissingDatabase(Exception exception) => Number(exception) == 1049;
    public bool IsConcurrencyConflict(Exception exception) => Number(exception) is 1205 or 1213;
}
