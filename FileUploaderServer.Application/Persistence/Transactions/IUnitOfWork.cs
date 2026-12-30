using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface IUnitOfWork
{
    Task<ITransactionScope> BeginAsync(CancellationToken cancellationToken);
    Task SaveAsync(CancellationToken cancellationToken);
    void DiscardChanges();
}
