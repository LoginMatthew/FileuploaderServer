using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FileUploaderServer.Models;

public sealed class SystemSettings
{
    [DatabaseGenerated(DatabaseGeneratedOption.None)]
    public int Id { get; set; } = 1;
    public DateTime? CreatedAt { get; set; }
    public DateTime? UpdatedAt { get; set; }

    [MaxLength(500)]
    public string Announcement { get; set; } = "";

    [MaxLength(500)]
    public string BlockedExtensions { get; set; } = "";

    public int HourlyUploadLimit { get; set; }
    public int DailyUploadLimit { get; set; }
    public int MaxFileSizeMiB { get; set; } = UploadSizeLimits.HardMaxFileMiB;
    public int MaxBatchSizeMiB { get; set; } = UploadSizeLimits.HardMaxBatchMiB;
}
