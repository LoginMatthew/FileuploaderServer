using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Contracts;

public sealed record UploadSource(string FileName, long Length, Func<Stream> OpenRead);
