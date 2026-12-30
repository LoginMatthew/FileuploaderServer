using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.Persistence;

public sealed class FileRepository(AppDbContext db) : IFileRepository
{
    public Task<DataFile?> FindAsync(Guid id, bool deleted, CancellationToken ct) =>
        db.DataFiles.IgnoreQueryFilters().SingleOrDefaultAsync(file => file.Id == id && (file.DeletedAt != null) == deleted, ct);
    public void AddRange(IEnumerable<DataFile> files) => db.DataFiles.AddRange(files);
    public async Task<PageResult<DataFile>> ListAsync(PageRequest request, Actor actor, CancellationToken ct)
    {
        var query = request.DeletedOnly
            ? db.DataFiles.IgnoreQueryFilters().AsNoTracking().Where(file => file.DeletedAt != null)
            : db.DataFiles.AsNoTracking();

        if (!actor.IsAdmin)
            query = query.Where(file => !file.IsPrivate || file.OwnerId == actor.Id);
        query = FileListQuery.Filter(query, request);

        return await PageQueries.ReadAsync(query, FileListQuery.Sort(query, request), request, file => file, ct);
    }
}
