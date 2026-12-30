using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.MySql;

public sealed class MySqlAccountLock(AppDbContext db) : IAccountLock
{
    public async Task AcquireAsync(long accountId, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Account locks require an active transaction.");

        await db.Database.SqlQuery<long>($"SELECT Id AS Value FROM Users WHERE Id = {accountId} FOR UPDATE")
            .ToListAsync(cancellationToken);
    }
}
