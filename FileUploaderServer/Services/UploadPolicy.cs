using System.Data;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace FileUploaderServer.Services;

public sealed class UploadPolicy(AppDbContext db, TimeProvider clock)
{
    public async Task<IDbContextTransaction> BeginUploadAsync(long accountId, CancellationToken cancellationToken)
    {
        var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken);

        try
        {
            // Serialize admission per account. The audit entry and the files are committed together.
            await db.Database.SqlQuery<long>($"SELECT Id AS Value FROM Users WHERE Id = {accountId} FOR UPDATE")
                .ToListAsync(cancellationToken);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    public async Task<(int Status, string Code, string Message)?> ValidateAsync(long accountId, IReadOnlyList<IFormFile> files,
        CancellationToken cancellationToken)
    {
        var settings = await db.SystemSettings.AsNoTracking().SingleAsync(setting => setting.Id == 1, cancellationToken);

        if (files.Any(file => file.Length > settings.MaxFileSizeMiB * UploadSizeLimits.BytesPerMiB))
            return (413, "errorConfiguredFileSize", "A file exceeds the configured per-file size limit.");

        if (files.Sum(file => file.Length) > settings.MaxBatchSizeMiB * UploadSizeLimits.BytesPerMiB)
            return (413, "errorConfiguredBatchSize", "The files exceed the configured total upload size limit.");

        var blocked = settings.BlockedExtensions.Split(',', StringSplitOptions.RemoveEmptyEntries);

        foreach (var file in files)
        {
            var name = file.FileName.Replace('\\', '/').Split('/')[^1].TrimEnd(' ', '.');

            if (blocked.Contains(Path.GetExtension(name).TrimStart('.'), StringComparer.OrdinalIgnoreCase))
                return (415, "errorBlockedExtension", "This file extension is blocked by the administrator.");
        }

        if (settings.HourlyUploadLimit == 0 && settings.DailyUploadLimit == 0)
            return null;

        var now = clock.GetUtcNow().UtcDateTime;
        var uploads = db.AuditEntries.Where(entry => entry.ActorId == accountId && entry.Action == AuditLog.Upload);

        if (settings.HourlyUploadLimit > 0 &&
            await uploads.Where(entry => entry.OccurredAt > now.AddHours(-1)).SumAsync(entry => entry.FileCount, cancellationToken)
                + files.Count > settings.HourlyUploadLimit)
            return (429, "errorHourlyQuota", "Your hourly file upload limit has been reached.");

        if (settings.DailyUploadLimit > 0 &&
            await uploads.Where(entry => entry.OccurredAt > now.AddDays(-1)).SumAsync(entry => entry.FileCount, cancellationToken)
                + files.Count > settings.DailyUploadLimit)
            return (429, "errorDailyQuota", "Your daily file upload limit has been reached.");

        return null;
    }
}
