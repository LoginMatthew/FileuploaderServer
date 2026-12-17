using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SystemController(AppDbContext db, AuditLog audit, TimeProvider clock) : ControllerBase
{
    [HttpGet("announcement")]
    public async Task<IActionResult> Announcement(CancellationToken cancellationToken)
    {
        var message = await db.SystemSettings.AsNoTracking().Where(item => item.Id == 1)
            .Select(item => item.Announcement).SingleAsync(cancellationToken);

        return Ok(new { message });
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpGet("upload-limits")]
    public async Task<ActionResult<UploadSizeLimits>> GetUploadLimits(CancellationToken cancellationToken) =>
        await db.SystemSettings.AsNoTracking().Where(item => item.Id == 1)
            .Select(item => new UploadSizeLimits(item.MaxFileSizeMiB, item.MaxBatchSizeMiB))
            .SingleAsync(cancellationToken);

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpGet("settings")]
    public async Task<ActionResult<SystemSettings>> Settings(CancellationToken cancellationToken) =>
        await db.SystemSettings.AsNoTracking().SingleAsync(item => item.Id == 1, cancellationToken);

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPut("settings")]
    public async Task<IActionResult> Update(UpdateSystemSettingsRequest request, CancellationToken cancellationToken)
    {
        var extensions = (request.BlockedExtensions ?? "")
            .Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(value => value.TrimStart('.').ToLowerInvariant())
            .Distinct()
            .ToArray();

        if (extensions.Any(value => value.Length is < 1 or > 12 || !value.All(char.IsAsciiLetterOrDigit)))
            return ApiProblem.Create(400, "errorExtensionsFormat", "Enter comma-separated file extensions, such as exe, bat, zip.");

        var settings = await db.SystemSettings.SingleAsync(item => item.Id == 1, cancellationToken);
        var maxFileSize = request.MaxFileSizeMiB ?? settings.MaxFileSizeMiB;
        var maxBatchSize = request.MaxBatchSizeMiB ?? settings.MaxBatchSizeMiB;

        if (maxFileSize > maxBatchSize)
            return ApiProblem.Create(400, "errorUploadLimitOrder", "The total upload limit must be at least the per-file limit.");

        settings.MaxFileSizeMiB = maxFileSize;
        settings.MaxBatchSizeMiB = maxBatchSize;
        settings.Announcement = request.Announcement?.Trim() ?? "";
        settings.BlockedExtensions = string.Join(',', extensions);
        settings.HourlyUploadLimit = request.HourlyUploadLimit;
        settings.DailyUploadLimit = request.DailyUploadLimit;

        settings.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "system.settings.updated", settings.Id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpGet("audit")]
    public async Task<ActionResult<PageResult<AuditEntry>>> Audit([FromQuery] AuditPageRequest pageRequest,
        CancellationToken cancellationToken)
    {
        var entries = AuditListQuery.Filter(db.AuditEntries.AsNoTracking(), pageRequest);
        var ordered = AuditListQuery.Sort(entries, pageRequest);

        return await PageQueries.ReadAsync(entries, ordered, pageRequest, entry => entry, cancellationToken);
    }
}
