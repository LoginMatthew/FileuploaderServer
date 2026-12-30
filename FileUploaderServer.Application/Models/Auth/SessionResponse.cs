namespace FileUploaderServer.Models;

public sealed record SessionResponse(string Token, DateTimeOffset ExpiresAt, long Id, string UserName, string Role);
