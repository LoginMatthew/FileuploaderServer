using System.ComponentModel.DataAnnotations;

namespace FileUploaderServer.Models;

public class PageRequest
{
    [Range(0, 1000000)]
    public int Page { get; init; }

    [Range(1, 100)]
    public int PageSize { get; init; } = 10;

    [StringLength(100)]
    public string? SelectedType { get; init; }

    [StringLength(150)]
    public string? FilterNameSearch { get; init; }

    [StringLength(30)]
    public string? SortBy { get; init; }

    public bool? IsDescendingOrder { get; init; }
    public bool DeletedOnly { get; init; }
}
