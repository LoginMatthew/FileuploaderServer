using FileUploaderServer.Models;
using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Contracts;

public sealed record SessionCredential(long UserId, string Token);
