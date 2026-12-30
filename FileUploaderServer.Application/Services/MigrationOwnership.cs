using FileUploaderServer.Application.Persistence;

namespace FileUploaderServer.Application.Services;

public sealed class MigrationOwnership(IDatabaseCatalog catalog)
{
    public async Task RequireEfOwnershipAsync(CancellationToken cancellationToken)
    {
        var tables = await catalog.TableNamesAsync(cancellationToken);

        if (tables.Contains("alembic_version") ||
            (tables.Contains("Users") && !tables.Contains("__EFMigrationsHistory")))
            throw new InvalidOperationException("Existing independently managed schema detected. EF initialization is refused; verify schema ownership first.");
    }
}
