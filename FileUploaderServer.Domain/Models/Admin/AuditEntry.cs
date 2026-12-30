namespace FileUploaderServer.Models;

public sealed class AuditEntry
{
    public long Id { get; set; }
    public DateTime OccurredAt { get; set; }
    public long? ActorId { get; set; }
    public string? ActorName { get; set; }
    public string Action { get; set; } = "";
    public string? Target { get; set; }

    public int FileCount { get; set; }
}
