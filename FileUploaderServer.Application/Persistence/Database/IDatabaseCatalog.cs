namespace FileUploaderServer.Application.Persistence;

public interface IDatabaseCatalog
{
    Task<IReadOnlySet<string>> TableNamesAsync(CancellationToken cancellationToken);
}
