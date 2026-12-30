namespace FileUploaderServer.Models;

public sealed record ProfileResponse(long Id, string UserName, string Role, string? Email,
    string? DisplayName, string? BirthName, string Language, string Theme);
