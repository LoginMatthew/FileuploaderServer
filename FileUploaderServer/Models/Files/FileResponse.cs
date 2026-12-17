namespace FileUploaderServer.Models;

public sealed record FileResponse(Guid Id, string Name, string Description, string? Uploader,
    DateTime? CreationDate, string FileType, bool IsPrivate, string DownloadName, bool CanManage, DateTime? UpdatedAt, DateTime? DeletedAt);
