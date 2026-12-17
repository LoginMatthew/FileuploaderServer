using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace FileUploaderServer.Models;

public sealed class DataFile
{
    [Column("id")]
    public Guid Id { get; set; }

    [Column("ownerId")]
    public long? OwnerId { get; set; }

    [Column("name")]
    public string Name { get; set; } = "";

    [Column("description")]
    public string Description { get; set; } = "";

    [Column("filePath")]
    public string? FilePath { get; set; }

    [Column("uploader")]
    public string? Uploader { get; set; }

    [Column("creationDate")]
    public DateTime? CreationDate { get; set; }

    public DateTime? UpdatedAt { get; set; }

    [ConcurrencyCheck]
    public DateTime? DeletedAt { get; set; }

    [Column("fileType")]
    public string? FileType { get; set; }

    [Column("isPrivate")]
    public bool IsPrivate { get; set; }
}
