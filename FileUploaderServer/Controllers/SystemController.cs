using FileUploaderServer.Application.Services;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileUploaderServer.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SystemController(SystemService system) : ControllerBase
{
    [HttpGet("announcement")]
    public async Task<IActionResult> Announcement(CancellationToken ct) =>
        Ok(new { message = (await system.ReadAsync(ct)).Announcement });

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpGet("upload-limits")]
    public async Task<ActionResult<UploadSizeLimits>> GetUploadLimits(CancellationToken ct)
    {
        var value = await system.ReadAsync(ct);

        return new UploadSizeLimits(value.MaxFileSizeMiB, value.MaxBatchSizeMiB);
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpGet("settings")]
    public async Task<ActionResult<SystemSettings>> Settings(CancellationToken ct) => await system.ReadAsync(ct);

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPut("settings")]
    public async Task<IActionResult> Update(UpdateSystemSettingsRequest request, CancellationToken ct)
    {
        await system.UpdateAsync(request, RequestActor.Required(User), ct);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpGet("audit")]
    public async Task<ActionResult<PageResult<AuditEntry>>> Audit([FromQuery] AuditPageRequest request, CancellationToken ct) =>
        await system.AuditAsync(request, ct);
}
