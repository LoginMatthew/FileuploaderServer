using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface IAuditRepository
{
    void Add(AuditEntry entry);
    Task<int> UploadedCountAsync(long accountId, DateTime since, CancellationToken cancellationToken);
    Task<PageResult<AuditEntry>> ListAsync(AuditPageRequest request, CancellationToken cancellationToken);
}
