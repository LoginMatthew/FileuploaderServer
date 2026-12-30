using System.Data;
using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FileUploaderServer.Infrastructure.Persistence;

public sealed class UnitOfWork(AppDbContext db, IDatabaseErrors errors) : IUnitOfWork
{
    public async Task<ITransactionScope> BeginAsync(CancellationToken ct) =>
        new TransactionScope(await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct));

    public async Task SaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException)
        {
            throw new RecordConflictException();
        }
        catch (DbUpdateException exception) when (errors.IsUniqueViolation(exception))
        {
            throw new DuplicateRecordException();
        }
    }

    public void DiscardChanges() => db.ChangeTracker.Clear();

    private sealed class TransactionScope(IDbContextTransaction transaction) : ITransactionScope
    {
        public Task CommitAsync(CancellationToken ct) => transaction.CommitAsync(ct);
        public ValueTask DisposeAsync() => transaction.DisposeAsync();
    }
}
