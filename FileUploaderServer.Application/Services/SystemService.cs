using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Services;

public sealed class SystemService(ISystemSettingsRepository settings, IAuditRepository entries, IUnitOfWork work,
    ActorAuthorization authorization, AuditWriter audit, TimeProvider clock)
{
    public Task<SystemSettings> ReadAsync(CancellationToken ct) => settings.ReadAsync(ct);
    public Task<PageResult<AuditEntry>> AuditAsync(AuditPageRequest request, CancellationToken ct) => entries.ListAsync(request, ct);

    public async Task UpdateAsync(UpdateSystemSettingsRequest request, Actor actor, CancellationToken ct)
    {
        var extensions = (request.BlockedExtensions ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value.TrimStart('.').ToLowerInvariant()).Distinct().ToArray();

        if (extensions.Any(value => value.Length is < 1 or > 12 || !value.All(char.IsAsciiLetterOrDigit)))
            throw new ApplicationProblem(400, "errorExtensionsFormat", "Enter comma-separated file extensions, such as exe, bat, zip.");

        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true);
        var value = await settings.ReadAsync(ct);
        var maxFileSize = request.MaxFileSizeMiB ?? value.MaxFileSizeMiB;
        var maxBatchSize = request.MaxBatchSizeMiB ?? value.MaxBatchSizeMiB;

        if (maxFileSize > maxBatchSize)
            throw new ApplicationProblem(400, "errorUploadLimitOrder", "The total upload limit must be at least the per-file limit.");

        value.MaxFileSizeMiB = maxFileSize;
        value.MaxBatchSizeMiB = maxBatchSize;
        value.Announcement = request.Announcement?.Trim() ?? "";
        value.BlockedExtensions = string.Join(',', extensions);
        value.HourlyUploadLimit = request.HourlyUploadLimit;
        value.DailyUploadLimit = request.DailyUploadLimit;
        value.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(actor, "system.settings.updated", value.Id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }
}
