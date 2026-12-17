using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed class UserModel
{
    public long Id { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    [ConcurrencyCheck]
    public DateTime? DeletedAt { get; set; }

    [MaxLength(100)]
    public string UserName { get; set; } = "";

    [MaxLength(254)]
    public string? Email { get; set; }

    [MaxLength(100)]
    public string? DisplayName { get; set; }

    [MaxLength(100)]
    public string? BirthName { get; set; }

    [MaxLength(2)]
    public string Language { get; set; } = "en";

    [MaxLength(5)]
    public string Theme { get; set; } = "light";

    public bool IsApproved { get; set; } = true;

    public string Password { get; set; } = "";
    public string? Roles { get; set; }
    public string Salt { get; set; } = "";

    [ConcurrencyCheck]
    public string? RefreshToken { get; set; }

    public DateTime? RefreshTokenExpiryTime { get; set; }
}
