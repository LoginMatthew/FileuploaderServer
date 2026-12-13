using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed class UserModel
{
    public long Id { get; set; }

    [MaxLength(100)]
    public string UserName { get; set; } = "";

    public string Password { get; set; } = "";
    public string? Roles { get; set; }
    public string Salt { get; set; } = "";

    [ConcurrencyCheck]
    public string? RefreshToken { get; set; }

    public DateTime? RefreshTokenExpiryTime { get; set; }
}
