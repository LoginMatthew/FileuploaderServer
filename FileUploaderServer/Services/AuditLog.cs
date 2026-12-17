using System.Security.Claims;
using FileUploaderServer.Context;
using FileUploaderServer.Models;

namespace FileUploaderServer.Services;

public sealed class AuditLog(AppDbContext db, TimeProvider clock)
{
    public const string Upload = "file.upload";

    public void Add(ClaimsPrincipal account, string action, string? target = null, int fileCount = 0)
    {
        long? accountId = long.TryParse(account.FindFirstValue("sub"), out var id) ? id : null;
        Add(accountId, account.Identity?.Name, action, target, fileCount);
    }

    public void Add(long? accountId, string? accountName, string action, string? target = null, int fileCount = 0)
    {
        db.AuditEntries.Add(new AuditEntry
        {
            OccurredAt = clock.GetUtcNow().UtcDateTime,
            ActorId = accountId,
            ActorName = accountName,
            Action = action,
            Target = target,
            FileCount = fileCount
        });
    }
}
