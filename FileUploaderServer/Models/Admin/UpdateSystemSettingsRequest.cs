using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed record UpdateSystemSettingsRequest(
    [StringLength(500)] string? Announcement,
    [StringLength(500)] string? BlockedExtensions,
    [Range(0, 100000)] int HourlyUploadLimit,
    [Range(0, 100000)] int DailyUploadLimit,
    [Range(1, UploadSizeLimits.HardMaxFileMiB)] int? MaxFileSizeMiB = null,
    [Range(1, UploadSizeLimits.HardMaxBatchMiB)] int? MaxBatchSizeMiB = null);
