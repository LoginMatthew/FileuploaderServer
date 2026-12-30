using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Services;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FileUploaderServer.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class FileController(FileService files) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<FileResponse>>> List([FromQuery] PageRequest request, CancellationToken ct) =>
        await files.ListAsync(request, RequestActor.Required(User), ct);

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpPost]
    [UploadRequestLimit]
    [RequestSizeLimit(FileStorage.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileStorage.MaxRequestBytes, ValueLengthLimit = 8192)]
    public async Task<ActionResult<IReadOnlyList<FileResponse>>> Upload([FromForm] FileUploadRequest request, CancellationToken ct)
    {
        var sources = request.Files.Select(file => new UploadSource(file.FileName, file.Length, file.OpenReadStream)).ToArray();
        var command = new UploadCommand(request.Name, request.Description, request.IsPrivate, sources);

        return StatusCode(201, await files.UploadAsync(command, RequestActor.Required(User), ct));
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id, [FromQuery] bool preview, CancellationToken ct)
    {
        var content = await files.ContentAsync(id, preview, RequestActor.Required(User), ct);
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox";

        return File(content.Stream, content.ContentType, content.DownloadName, enableRangeProcessing: true);
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateFileRequest request, CancellationToken ct)
    {
        await files.UpdateAsync(id, request, RequestActor.Required(User), ct);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        await files.DeleteAsync(id, RequestActor.Required(User), ct);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPost("{id:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken ct)
    {
        await files.RestoreAsync(id, RequestActor.Required(User), ct);

        return NoContent();
    }
}
