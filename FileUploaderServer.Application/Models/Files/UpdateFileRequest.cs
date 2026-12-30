using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record UpdateFileRequest(
    [Required, StringLength(255)] string Name,
    [StringLength(2000)] string? Description,
    bool IsPrivate);
