namespace FileUploaderServer.Models;

public sealed class UserModel
{
    public long Id { get; set; }
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string UserName { get; set; } = "";
    public string? Email { get; set; }
    public string? DisplayName { get; set; }
    public string? BirthName { get; set; }
    public string Language { get; set; } = "en";
    public string Theme { get; set; } = "light";

    public bool IsApproved { get; set; } = true;

    public string Password { get; set; } = "";
    public string? Roles { get; set; }
    public string Salt { get; set; } = "";
    public string? RefreshToken { get; set; }

    public DateTime? RefreshTokenExpiryTime { get; set; }
}
