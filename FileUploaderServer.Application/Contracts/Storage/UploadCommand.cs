using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Contracts;

public sealed record UploadCommand(string? Name, string? Description, bool IsPrivate, IReadOnlyList<UploadSource> Files);
