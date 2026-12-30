namespace FileUploaderServer.Models;

public sealed class DataFile
{
    public Guid Id { get; set; }
    public long? OwnerId { get; set; }
    public string Name { get; set; } = "";
    public string Description { get; set; } = "";
    public string? FilePath { get; set; }
    public string? Uploader { get; set; }
    public DateTime? CreationDate { get; set; }

    public DateTime? UpdatedAt { get; set; }
    public DateTime? DeletedAt { get; set; }
    public string? FileType { get; set; }
    public bool IsPrivate { get; set; }
}
