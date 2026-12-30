using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Services;

public sealed class AuditWriter(IAuditRepository entries, TimeProvider clock)
{
    public void Add(Actor actor, string action, string? target = null, int fileCount = 0) =>
        entries.Add(new AuditEntry
        {
            ActorId = actor.Id,
            ActorName = actor.Name,
            Action = action,
            Target = target,
            FileCount = fileCount,
            OccurredAt = clock.GetUtcNow().UtcDateTime
        });
}
