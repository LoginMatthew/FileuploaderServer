using FileUploaderServer.Models;
using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Contracts;

public interface ITokenService
{
    IssuedSession StartSession(UserModel user);
    IssuedSession RefreshSession(UserModel user);
    bool IsActive(UserModel user, string token);
    bool IsAccessSessionActive(UserModel user, string? sessionId);
}
