namespace FileUploaderServer.Application.Persistence;

public interface IDatabaseErrors
{
    bool IsUniqueViolation(Exception exception);
    bool IsMissingSchema(Exception exception);
    bool IsMissingDatabase(Exception exception);
    bool IsConcurrencyConflict(Exception exception);
}
