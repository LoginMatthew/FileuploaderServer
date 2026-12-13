using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record RegistrationRequest(
    [Required, StringLength(100)] string UserName,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [StringLength(32)] string? Role);
