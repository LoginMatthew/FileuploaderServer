using FileUploaderServer.Application.Persistence;
using Microsoft.Data.SqlClient;

namespace FileUploaderServer.Infrastructure.SqlServer;

public sealed class SqlServerDatabaseErrors : IDatabaseErrors
{
    private static int? Number(Exception exception) => (exception.GetBaseException() as SqlException)?.Number;
    public bool IsUniqueViolation(Exception exception) => Number(exception) is 2601 or 2627;
    public bool IsMissingSchema(Exception exception) => Number(exception) is 207 or 208;
    public bool IsMissingDatabase(Exception exception) => Number(exception) == 4060;
    public bool IsConcurrencyConflict(Exception exception) => Number(exception) is 1205 or 1222;
}
