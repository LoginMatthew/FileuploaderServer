using FileUploaderServer.Models;

namespace FileUploaderServer.Services;

public sealed record IssuedSession(SessionResponse Response, string RefreshToken, DateTimeOffset ExpiresAt);
