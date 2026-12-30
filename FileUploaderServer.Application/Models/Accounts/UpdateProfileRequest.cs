using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record UpdateProfileRequest(
    [StringLength(100)] string? DisplayName,
    [StringLength(100)] string? BirthName,
    [Required, RegularExpression("^(en|hu|de|ja|fr)$")] string Language,
    [Required, RegularExpression("^(light|dark)$")] string Theme);
