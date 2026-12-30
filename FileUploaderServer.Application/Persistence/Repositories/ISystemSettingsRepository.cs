using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface ISystemSettingsRepository
{
    Task<SystemSettings> ReadAsync(CancellationToken cancellationToken);
}
