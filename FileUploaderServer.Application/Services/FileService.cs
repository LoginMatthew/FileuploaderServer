using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Services;

public sealed class FileService(IFileRepository files, IFileStorage storage, IUnitOfWork work,
    ActorAuthorization authorization, AuditWriter audit, UploadPolicy policy, TimeProvider clock)
{
    public async Task<PageResult<FileResponse>> ListAsync(PageRequest request, Actor actor, CancellationToken ct)
    {
        if (request.DeletedOnly && !actor.IsAdmin)
            throw new ApplicationProblem(403);

        var page = await files.ListAsync(request, actor, ct);

        return new(page.Summary, page.ListOfData.Select(file => ToResponse(file, actor)).ToArray());
    }

    public async Task<IReadOnlyList<FileResponse>> UploadAsync(UploadCommand request, Actor actor, CancellationToken ct)
    {
        if (request.Files.Count > 1 && (request.Name is not null || request.Description is not null))
            throw new ApplicationProblem(400, "errorBatchMetadata", "A custom name and description apply to a single file.");

        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, uploader: true);
        await policy.ValidateAsync(actor.Id, request.Files, ct);
        var uploaded = new List<DataFile>(request.Files.Count);
        var commitStarted = false;

        try
        {
            foreach (var source in request.Files)
            {
                var id = Guid.NewGuid();
                var originalName = Path.GetFileName(source.FileName.Replace('\\', '/'));
                var storageName = await storage.SaveAsync(id, source, ct);
                uploaded.Add(new DataFile
                {
                    Id = id,
                    OwnerId = actor.Id,
                    Uploader = actor.Name,
                    Name = string.IsNullOrWhiteSpace(request.Name) ? originalName : request.Name.Trim(),
                    Description = request.Description?.Trim() ?? "",
                    FilePath = storageName,
                    FileType = storage.GetContentType(originalName),
                    IsPrivate = request.IsPrivate,
                    CreationDate = clock.GetUtcNow().UtcDateTime
                });
            }

            files.AddRange(uploaded);
            audit.Add(actor, "file.upload", uploaded.Count == 1 ? uploaded[0].Id.ToString() : null, uploaded.Count);
            await work.SaveAsync(ct);
            commitStarted = true;
            await transaction.CommitAsync(ct);
        }
        catch
        {
            // A failed commit may have succeeded at the server. Retain bytes when its outcome is unknown.

            if (!commitStarted)
                foreach (var file in uploaded)
                    storage.DeleteSavedFile(file.FilePath!);

            throw;
        }

        return uploaded.Select(file => ToResponse(file, actor)).ToArray();
    }

    public async Task<FileContent> ContentAsync(Guid id, bool preview, Actor actor, CancellationToken ct)
    {
        var file = await RequireAsync(id, false, ct);

        if ((file.IsPrivate && !CanManage(file, actor)) || storage.ResolvePath(file) is not { } path)
            throw new ApplicationProblem(404);

        var contentType = storage.GetStoredContentType(file);

        if (preview && contentType == "application/octet-stream")
            throw new ApplicationProblem(415, "errorPreviewType", "Preview is unavailable for this file type.");

        FileStream stream;

        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete,
                81920, FileOptions.Asynchronous);
        }
        catch (IOException)
        {
            throw new ApplicationProblem(404);
        }
        catch (UnauthorizedAccessException)
        {
            throw new ApplicationProblem(404);
        }

        try
        {
            if (!preview)
            {
                audit.Add(actor, "file.download", id.ToString());
                await work.SaveAsync(ct);
            }

            return new(stream, contentType, preview ? null : storage.GetDownloadName(file));
        }
        catch
        {
            await stream.DisposeAsync();
            throw;
        }
    }

    public async Task UpdateAsync(Guid id, UpdateFileRequest request, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, uploader: true);
        var file = await RequireManagedAsync(id, actor, ct);
        file.Name = request.Name.Trim();
        file.Description = request.Description?.Trim() ?? "";
        file.IsPrivate = request.IsPrivate;
        file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(actor, "file.updated", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task DeleteAsync(Guid id, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, uploader: true);
        var file = await RequireManagedAsync(id, actor, ct);
        file.DeletedAt = file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(actor, "file.deleted", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RestoreAsync(Guid id, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true);
        var file = await RequireAsync(id, true, ct);

        if (storage.ResolvePath(file) is null)
            throw new ApplicationProblem(409, "errorFileMissing", "The stored file is missing and cannot be restored.");

        file.DeletedAt = null;
        file.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        audit.Add(actor, "file.restored", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task<DataFile> RequireAsync(Guid id, bool deleted, CancellationToken ct) =>
        await files.FindAsync(id, deleted, ct) ?? throw new ApplicationProblem(404);

    private async Task<DataFile> RequireManagedAsync(Guid id, Actor actor, CancellationToken ct)
    {
        var file = await RequireAsync(id, false, ct);

        return CanManage(file, actor) ? file : throw new ApplicationProblem(404);
    }

    private static bool CanManage(DataFile file, Actor actor) => actor.IsAdmin || file.OwnerId == actor.Id;
    private FileResponse ToResponse(DataFile file, Actor actor) => new(file.Id, file.Name, file.Description, file.Uploader, file.CreationDate, storage.GetStoredContentType(file), file.IsPrivate, storage.GetDownloadName(file), file.DeletedAt is null && actor.CanUpload && CanManage(file, actor), file.UpdatedAt, file.DeletedAt);
}
