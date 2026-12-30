using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Contracts;

public sealed record FileContent(Stream Stream, string ContentType, string? DownloadName);
