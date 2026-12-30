using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record RegistrationRequest(
    [Required, StringLength(100)] string UserName,
    [Required, StringLength(128, MinimumLength = 8)] string Password,
    [Required, EmailAddress, StringLength(254)] string Email,
    [StringLength(32)] string? Role);
