using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Contracts;

public sealed record Actor(long Id, string Name, string Role, string? SessionId)
{
    public bool IsAdmin => Role == AccountRoles.Administrator;
    public bool CanUpload => IsAdmin || Role == AccountRoles.User;
}
