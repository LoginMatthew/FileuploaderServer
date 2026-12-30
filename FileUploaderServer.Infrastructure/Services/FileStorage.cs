using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;
using Microsoft.AspNetCore.StaticFiles;

namespace FileUploaderServer.Services;

public sealed class FileStorage(IWebHostEnvironment environment, IConfiguration configuration, ILogger<FileStorage> logger) : IFileStorage
{
    public const long MaxFileBytes = UploadSizeLimits.HardMaxFileMiB * UploadSizeLimits.BytesPerMiB;
    public const long MaxBatchBytes = UploadSizeLimits.HardMaxBatchMiB * UploadSizeLimits.BytesPerMiB;
    public const long MaxRequestBytes = MaxBatchBytes + 1024 * 1024;
    public const int MaxFileCount = 10;

    private readonly string root = Path.GetFullPath(
        configuration["FileStorage:RootPath"] ?? Path.Combine("Resources", "Files"),
        environment.ContentRootPath);
    private readonly FileExtensionContentTypeProvider contentTypes = new();

    private static readonly HashSet<string> PreviewTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        "image/jpeg", "image/png", "image/gif", "image/webp", "image/bmp", "image/avif",
        "video/mp4", "video/webm", "video/ogg", "audio/mpeg", "audio/mp4", "audio/wav",
        "audio/ogg", "audio/webm", "audio/flac", "audio/x-wav"
    };

    public static string GetFileName(string clientName)
    {
        var name = Path.GetFileName(clientName.Replace('\\', '/'));

        return name.Length > 255 ? name[..255] : name;
    }

    public static string GetExtension(string fileName)
    {
        var extension = Path.GetExtension(fileName);

        return extension.Length is >= 2 and <= 12 && extension[1..].All(char.IsAsciiLetterOrDigit)
            ? extension.ToLowerInvariant()
            : "";
    }

    public string GetContentType(string fileName)
    {
        if (contentTypes.TryGetContentType(fileName, out var type) && PreviewTypes.Contains(type))
            return type;

        return "application/octet-stream";
    }

    public async Task<string> SaveAsync(Guid id, UploadSource file, CancellationToken cancellationToken)
    {
        Directory.CreateDirectory(root);
        var storageName = id.ToString("N") + GetExtension(GetFileName(file.FileName));
        var path = Path.Combine(root, storageName);

        var created = false;

        try
        {
            await using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write,
                FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan);
            created = true;
            await using var input = file.OpenRead();
            await input.CopyToAsync(stream, cancellationToken);
        }
        catch
        {
            if (created)
                DeleteSavedFile(storageName);

            throw;
        }

        return storageName;
    }

    public string? ResolvePath(DataFile file)
    {
        if (string.IsNullOrEmpty(file.FilePath))
            return null;

        var parts = file.FilePath.Replace('\\', '/').Split('/');

        if (parts.Length == 1 && string.Equals(parts[0], file.Id.ToString("N") + GetExtension(parts[0]),
                StringComparison.OrdinalIgnoreCase))
            return GetSafePath(parts);

        if (parts.Length == 5 && string.Equals(parts[0], "Resources", StringComparison.OrdinalIgnoreCase)
            && string.Equals(parts[1], "Files", StringComparison.OrdinalIgnoreCase)
            && string.Equals(parts[2], file.Uploader, StringComparison.OrdinalIgnoreCase)
            && (string.Equals(parts[3], "Public", StringComparison.OrdinalIgnoreCase)
                || string.Equals(parts[3], "Private", StringComparison.OrdinalIgnoreCase)))
            return GetSafePath(parts[2..]);

        return null;
    }

    public string GetDownloadName(DataFile file)
    {
        var name = GetFileName(file.Name);

        if (string.IsNullOrWhiteSpace(name))
            name = file.Id.ToString("N");

        var extension = GetExtension(file.FilePath ?? "");

        return extension.Length > 0 && !name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)
            ? name + extension
            : name;
    }

    public string GetStoredContentType(DataFile file) => GetContentType( GetFileName(file.FilePath ?? ""));

    public void DeleteSavedFile(string storageName) => DeletePath(Path.Combine(root, storageName));

    private string? GetSafePath(string[] parts)
    {
        var path = root;

        foreach (var part in parts)
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith(' ') || part.EndsWith('.')
                || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || part.Contains(':'))
                return null;

            path = Path.Combine(path, part);

            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                    return null;
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }

        return System.IO.File.Exists(path) ? path : null;
    }

    private void DeletePath(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (IOException exception)
        {
            logger.LogWarning(exception, "A stored file could not be cleaned up.");
        }
        catch (UnauthorizedAccessException exception)
        {
            logger.LogWarning(exception, "A stored file could not be cleaned up.");
        }
    }
}
