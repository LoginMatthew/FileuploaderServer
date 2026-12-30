using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.SqlServer;

public sealed class SqlServerAccountLock(AppDbContext db) : IAccountLock
{
    public async Task AcquireAsync(long accountId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Account locks require an active transaction.");

        await db.Database.SqlQuery<long>($"SELECT Id AS Value FROM dbo.Users WITH (UPDLOCK) WHERE Id = {accountId}")
            .ToListAsync(cancellationToken);
    }
}
