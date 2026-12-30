using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Services;

public sealed class UploadPolicy(ISystemSettingsRepository settings, IAuditRepository audit, TimeProvider clock)
{
    public async Task ValidateAsync(long accountId, IReadOnlyList<UploadSource> files, CancellationToken ct)
    {
        if (files.Count == 0 || files.Any(file => file.Length <= 0))
            throw new ApplicationProblem(400, "errorEmptyUpload", "Choose at least one non-empty file.");

        if (files.Count > 10 || files.Any(file => file.Length > 25 * UploadSizeLimits.BytesPerMiB)
            || files.Sum(file => file.Length) > 100 * UploadSizeLimits.BytesPerMiB)
            throw new ApplicationProblem(413, "errorUploadLimits", "Maximum 10 files, 25 MiB per file and 100 MiB per upload.");

        var limits = await settings.ReadAsync(ct);

        if (files.Any(file => file.Length > limits.MaxFileSizeMiB * UploadSizeLimits.BytesPerMiB))
            throw new ApplicationProblem(413, "errorConfiguredFileSize", "A file exceeds the configured per-file size limit.");

        if (files.Sum(file => file.Length) > limits.MaxBatchSizeMiB * UploadSizeLimits.BytesPerMiB)
            throw new ApplicationProblem(413, "errorConfiguredBatchSize", "The files exceed the configured total upload size limit.");

        var blocked = limits.BlockedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries);

        foreach (var file in files)
        {
            var name = file.FileName.Replace('\\', '/').Split('/')[^1].TrimEnd(' ', '.');

            if (blocked.Contains(Path.GetExtension(name).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
                throw new ApplicationProblem(415, "errorBlockedExtension", "This file extension is blocked by the administrator.");
        }

        var now = clock.GetUtcNow().UtcDateTime;

        if (limits.HourlyUploadLimit > 0 && await audit.UploadedCountAsync(accountId, now.AddHours(-1), ct)
            + files.Count > limits.HourlyUploadLimit)
            throw new ApplicationProblem(429, "errorHourlyQuota", "Your hourly file upload limit has been reached.");

        if (limits.DailyUploadLimit > 0 && await audit.UploadedCountAsync(accountId, now.AddDays(-1), ct)
            + files.Count > limits.DailyUploadLimit)
            throw new ApplicationProblem(429, "errorDailyQuota", "Your daily file upload limit has been reached.");
    }
}
