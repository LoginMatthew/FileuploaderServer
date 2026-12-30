namespace FileUploaderServer.Application.Persistence;

public interface IAccountLock
{
    Task AcquireAsync(long accountId, CancellationToken cancellationToken);
}
