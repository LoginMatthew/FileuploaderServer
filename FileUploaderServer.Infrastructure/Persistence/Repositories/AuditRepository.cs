using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.Persistence;

public sealed class AuditRepository(AppDbContext db) : IAuditRepository
{
    public void Add(AuditEntry entry) => db.AuditEntries.Add(entry);
    public Task<int> UploadedCountAsync(long accountId, DateTime since, CancellationToken ct) =>
        db.AuditEntries.Where(entry => entry.ActorId == accountId && entry.Action == "file.upload" && entry.OccurredAt > since)
            .SumAsync(entry => entry.FileCount, ct);
    public async Task<PageResult<AuditEntry>> ListAsync(AuditPageRequest request, CancellationToken ct)
    {
        var query = AuditListQuery.Filter(db.AuditEntries.AsNoTracking(), request);

        return await PageQueries.ReadAsync(query, AuditListQuery.Sort(query, request), request, entry => entry, ct);
    }
}
