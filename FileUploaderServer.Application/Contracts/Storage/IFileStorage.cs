using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Contracts;

public interface IFileStorage
{
    string GetContentType(string fileName);
    string GetStoredContentType(DataFile file);
    string GetDownloadName(DataFile file);
    string? ResolvePath(DataFile file);
    Task<string> SaveAsync(Guid id, UploadSource source, CancellationToken cancellationToken);
    void DeleteSavedFile(string storageName);
}
