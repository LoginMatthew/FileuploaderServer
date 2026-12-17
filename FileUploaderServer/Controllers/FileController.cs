using System.Security.Claims;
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
public sealed class FileController(AppDbContext db, FileStorage storage, TimeProvider clock, AuditLog audit, UploadPolicy policy) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<FileResponse>>> List([FromQuery] PageRequest pageRequest, CancellationToken cancellationToken)
    {
        if (pageRequest.DeletedOnly && !IsAdmin)
            return Forbid();

        var files = pageRequest.DeletedOnly
            ? db.DataFiles.IgnoreQueryFilters().AsNoTracking().Where(file => file.DeletedAt != null)
            : db.DataFiles.AsNoTracking();

        if (!IsAdmin)
        {
            var accountId = CurrentUserId;
            files = files.Where(file => !file.IsPrivate || file.OwnerId == accountId);
        }

        files = FileListQuery.Filter(files, pageRequest);
        var ordered = FileListQuery.Sort(files, pageRequest);

        return await PageQueries.ReadAsync(files, ordered, pageRequest, ToResponse, cancellationToken);
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpPost]
    [UploadRequestLimit]
    [RequestSizeLimit(FileStorage.MaxRequestBytes)]
    [RequestFormLimits(MultipartBodyLengthLimit = FileStorage.MaxRequestBytes, ValueLengthLimit = 8192)]
    public async Task<ActionResult<IReadOnlyList<FileResponse>>> Upload(
        [FromForm] FileUploadRequest request, CancellationToken cancellationToken)
    {
        if (request.Files.Count == 0 || request.Files.Any(file => file.Length == 0))
            return ApiProblem.Create(400, "errorEmptyUpload", "Choose at least one non-empty file.");

        if (request.Files.Count > FileStorage.MaxFileCount || request.Files.Any(file => file.Length > FileStorage.MaxFileBytes)
            || request.Files.Sum(file => file.Length) > FileStorage.MaxBatchBytes)
            return ApiProblem.Create(413, "errorUploadLimits", "Maximum 10 files, 25 MiB per file and 100 MiB per upload.");

        if (request.Files.Count > 1 && (request.Name is not null || request.Description is not null))
            return ApiProblem.Create(400, "errorBatchMetadata", "A custom name and description apply to a single file.");

        var accountId = CurrentUserId;
        await using var transaction = await policy.BeginUploadAsync(accountId, cancellationToken);

        if (await policy.ValidateAsync(accountId, request.Files, cancellationToken) is { } rejection)
            return ApiProblem.Create(rejection.Status, rejection.Code, rejection.Message);

        var uploaded = new List<DataFile>(request.Files.Count);

        try
        {
            foreach (var file in request.Files)
            {
                var id = Guid.NewGuid();
                var originalName = FileStorage.GetFileName(file.FileName);
                var fileType = storage.GetContentType(originalName);
                var storageName = await storage.SaveAsync(id, file, cancellationToken);
                uploaded.Add(new DataFile
                {
                    Id = id,
                    OwnerId = accountId,
                    Uploader = User.Identity!.Name,
                    Name = string.IsNullOrWhiteSpace(request.Name) ? originalName : request.Name.Trim(),
                    Description = request.Description?.Trim() ?? "",
                    FilePath = storageName,
                    FileType = fileType,
                    IsPrivate = request.IsPrivate,
                    CreationDate = clock.GetUtcNow().UtcDateTime
                });
            }

            db.DataFiles.AddRange(uploaded);
            audit.Add(User, AuditLog.Upload, uploaded.Count == 1 ? uploaded[0].Id.ToString() : null, uploaded.Count);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            foreach (var file in uploaded)
                storage.DeleteSavedFile(file.FilePath!);

            throw;
        }

        return StatusCode(StatusCodes.Status201Created, uploaded.Select(ToResponse).ToArray());
    }

    [HttpGet("{id:guid}/content")]
    public async Task<IActionResult> Content(Guid id, [FromQuery] bool preview, CancellationToken cancellationToken)
    {
        var file = await db.DataFiles.AsNoTracking().SingleOrDefaultAsync(item => item.Id == id, cancellationToken);

        if (file is null || (file.IsPrivate && !CanManage(file)) || storage.ResolvePath(file) is not { } path)
            return NotFound();

        var type = storage.GetStoredContentType(file);

        if (preview && type == "application/octet-stream")
            return ApiProblem.Create(415, "errorPreviewType", "Preview is unavailable for this file type.");

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox";

        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                81920, FileOptions.Asynchronous);

            try
            {
                if (!preview)
                {
                    audit.Add(User, "file.download", id.ToString());
                    await db.SaveChangesAsync(cancellationToken);
                }

                return File(stream, type, preview ? null : storage.GetDownloadName(file), enableRangeProcessing: true);
            }
            catch
            {
                await stream.DisposeAsync();
                throw;
            }
        }
        catch (FileNotFoundException)
        {
            return NotFound();
        }
        catch (DirectoryNotFoundException)
        {
            return NotFound();
        }
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateFileRequest request, CancellationToken cancellationToken)
    {
        var file = await db.DataFiles.FindAsync([id], cancellationToken);

        if (file is null || !CanManage(file))
            return NotFound();

        file.Name = request.Name.Trim();
        file.Description = request.Description?.Trim() ?? "";
        file.IsPrivate = request.IsPrivate;
        file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "file.updated", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Uploaders)]
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var file = await db.DataFiles.FindAsync([id], cancellationToken);

        if (file is null || !CanManage(file))
            return NotFound();

        file.DeletedAt = file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "file.deleted", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    [Authorize(Roles = AccountRoles.Administrator)]
    [HttpPost("{id:guid}/restore")]
    public async Task<IActionResult> Restore(Guid id, CancellationToken cancellationToken)
    {
        var file = await db.DataFiles.IgnoreQueryFilters()
            .SingleOrDefaultAsync(item => item.Id == id && item.DeletedAt != null, cancellationToken);

        if (file is null)
            return NotFound();

        if (storage.ResolvePath(file) is null)
            return ApiProblem.Create(409, "errorFileMissing", "The stored file is missing and cannot be restored.");

        file.DeletedAt = null;
        file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(User, "file.restored", id.ToString());
        await db.SaveChangesAsync(cancellationToken);

        return NoContent();
    }

    private bool IsAdmin => User.IsInRole(AccountRoles.Administrator);
    private long CurrentUserId => long.Parse(User.FindFirstValue("sub")!, System.Globalization.CultureInfo.InvariantCulture);
    private bool CanManage(DataFile file) => IsAdmin || file.OwnerId == CurrentUserId;

    private FileResponse ToResponse(DataFile file) => new(file.Id, file.Name, file.Description, file.Uploader,
        file.CreationDate, storage.GetStoredContentType(file), file.IsPrivate, storage.GetDownloadName(file),
        file.DeletedAt is null && (IsAdmin || (User.IsInRole(AccountRoles.User) && file.OwnerId == CurrentUserId)),
        file.UpdatedAt, file.DeletedAt);
}
