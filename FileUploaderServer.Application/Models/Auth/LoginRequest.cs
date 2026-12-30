using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record LoginRequest(
    [Required, StringLength(100)] string UserName,
    [Required, StringLength(1024)] string Password);
