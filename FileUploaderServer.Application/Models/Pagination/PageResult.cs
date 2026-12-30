namespace FileUploaderServer.Models;

public sealed record PageResult<T>(PageSummary Summary, IReadOnlyList<T> ListOfData);
