using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record UpdateUserRequest(
    [StringLength(128, MinimumLength = 8)] string? NewPassword,
    [StringLength(32)] string? Role);
