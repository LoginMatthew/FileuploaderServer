using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface ITransactionScope : IAsyncDisposable
{
    Task CommitAsync(CancellationToken cancellationToken);
}
