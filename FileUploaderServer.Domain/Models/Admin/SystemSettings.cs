namespace FileUploaderServer.Models;

public sealed class SystemSettings
{
    public int Id { get; set; } = 1;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }
    public string Announcement { get; set; } = "";
    public string BlockedExtensions { get; set; } = "";

    public int HourlyUploadLimit { get; set; }
    public int DailyUploadLimit { get; set; }
    public int MaxFileSizeMiB { get; set; } = UploadSizeLimits.HardMaxFileMiB;
    public int MaxBatchSizeMiB { get; set; } = UploadSizeLimits.HardMaxBatchMiB;
}
