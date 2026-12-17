using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public sealed class AuditPageRequest : PageRequest
{
    [MaxLength(30)]
    public string[] ActionMatches { get; init; } = [];
}
