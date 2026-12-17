using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed class AuditEntry
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public long? ActorId { get; set; }

    [MaxLength(100)]
    public string? ActorName { get; set; }

    [MaxLength(40)]
    public string Action { get; set; } = "";

    [MaxLength(100)]
    public string? Target { get; set; }

    public int FileCount { get; set; }
}
