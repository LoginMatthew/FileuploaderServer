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
public sealed class FileController(AppDbContext db, FileStorage storage, TimeProvider clock) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PageResult<FileResponse>>> List([FromQuery] PageRequest page, CancellationToken cancellationToken)
    {
        var files = db.DataFiles.AsNoTracking();
        if (!IsAdmin)
        {
            var accountId = CurrentUserId;
            files = files.Where(file => !file.IsPrivate || file.OwnerId == accountId);
        }

        if (!string.IsNullOrWhiteSpace(page.FilterNameSearch))
        {
            var search = page.FilterNameSearch.Trim().ToLowerInvariant();
            files = files.Where(file => file.Name.ToLower().Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(page.SelectedType)
            && !string.Equals(page.SelectedType, "all", StringComparison.OrdinalIgnoreCase))
        {
            var type = page.SelectedType.Trim().ToLowerInvariant();
            files = files.Where(file => file.FileType != null && file.FileType.ToLower().Contains(type));
        }

        var ordered = page.IsDescendingOrder ? files.OrderByDescending(file => file.Name) : files.OrderBy(file => file.Name);
        var count = await files.CountAsync(cancellationToken);
        var items = await ordered.ThenBy(file => file.Id).Skip(page.Page * page.PageSize)
            .Take(page.PageSize).ToListAsync(cancellationToken);
        return new PageResult<FileResponse>(
            new PageSummary(count, (int)Math.Ceiling((double)count / page.PageSize), page.Page),
            items.Select(ToResponse).ToArray());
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
            return Problem("Choose at least one file. Empty files cannot be uploaded.", statusCode: 400);

        if (request.Files.Count > FileStorage.MaxFileCount || request.Files.Any(file => file.Length > FileStorage.MaxFileBytes)
            || request.Files.Sum(file => file.Length) > FileStorage.MaxBatchBytes)
            return Problem("Maximum 10 files, 25 MiB per file and 100 MiB per upload.", statusCode: 413);

        if (request.Files.Count > 1 && (request.Name is not null || request.Description is not null))
            return Problem("A custom name and description apply to a single file.", statusCode: 400);

        var accountId = CurrentUserId;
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
            await db.SaveChangesAsync(cancellationToken);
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
            return StatusCode(StatusCodes.Status415UnsupportedMediaType);

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        Response.Headers.ContentSecurityPolicy = "sandbox";
        try
        {
            var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                81920, FileOptions.Asynchronous);
            return File(stream, type, preview ? null : storage.GetDownloadName(file), enableRangeProcessing: true);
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

        // Legacy uploads can contain several records for the same physical file.
        var hasOtherReference = await db.DataFiles.AnyAsync(
            item => item.Id != id && item.FilePath == file.FilePath, cancellationToken);
        db.DataFiles.Remove(file);
        await db.SaveChangesAsync(cancellationToken);

        if (!hasOtherReference)
            storage.Delete(file);

        return NoContent();
    }

    private bool IsAdmin => User.IsInRole(AccountRoles.Administrator);
    private long CurrentUserId => long.Parse(User.FindFirstValue("sub")!, System.Globalization.CultureInfo.InvariantCulture);
    private bool CanManage(DataFile file) => IsAdmin || file.OwnerId == CurrentUserId;

    private FileResponse ToResponse(DataFile file) => new(file.Id, file.Name, file.Description, file.Uploader,
        file.CreationDate, storage.GetStoredContentType(file), file.IsPrivate, storage.GetDownloadName(file),
        IsAdmin || (User.IsInRole(AccountRoles.User) && file.OwnerId == CurrentUserId));
}
