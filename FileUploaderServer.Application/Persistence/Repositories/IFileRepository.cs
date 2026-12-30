using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface IFileRepository
{
    Task<DataFile?> FindAsync(Guid id, bool deleted, CancellationToken cancellationToken);
    Task<PageResult<DataFile>> ListAsync(PageRequest request, Actor actor, CancellationToken cancellationToken);
    void AddRange(IEnumerable<DataFile> files);
}
