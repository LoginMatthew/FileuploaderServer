using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Contracts;

public sealed class ApplicationProblem(int status, string? code = null, string? title = null) : Exception(title)
{
    public int Status { get; } = status;
    public string? Code { get; } = code;
    public string? Title { get; } = title;
}
