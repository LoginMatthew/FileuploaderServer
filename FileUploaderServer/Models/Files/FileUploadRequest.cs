using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed class FileUploadRequest
{
    public List<IFormFile> Files { get; init; } = [];
    public bool IsPrivate { get; init; }

    [StringLength(255)]
    public string? Name { get; init; }

    [StringLength(2000)]
    public string? Description { get; init; }
}
