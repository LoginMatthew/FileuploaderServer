using FileUploaderServer.Models;

namespace FileUploaderServer.Services;

internal static class FileListQuery
{
    internal static IQueryable<DataFile> Filter(IQueryable<DataFile> files, PageRequest page)
    {
        if (PageQueries.SearchTerm(page) is { } search)
        {
            files = files.Where(file => file.Name.ToLower().Contains(search) || file.Description.ToLower().Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(page.SelectedType)
            && !string.Equals(page.SelectedType, "all", StringComparison.OrdinalIgnoreCase))
        {
            var type = page.SelectedType.Trim().ToLowerInvariant();
            files = files.Where(file => file.FileType != null && file.FileType.ToLower().Contains(type));
        }

        return files;
    }

    internal static IOrderedQueryable<DataFile> Sort(IQueryable<DataFile> files, PageRequest page)
    {
        var descending = page.IsDescendingOrder == true;
        var ordered = page.SortBy?.Trim().ToLowerInvariant() switch
        {
            "uploader" => PageQueries.OrderBy(files, file => file.Uploader, descending),
            "created" => PageQueries.OrderBy(files, file => file.CreationDate, descending),
            "updated" => PageQueries.OrderBy(files, file => file.UpdatedAt, descending),
            "deleted" => PageQueries.OrderBy(files, file => file.DeletedAt, descending),
            "type" => PageQueries.OrderBy(files, file => file.FileType, descending),
            "visibility" => PageQueries.OrderBy(files, file => file.IsPrivate, descending),
            _ => PageQueries.OrderBy(files, file => file.Name, descending)
        };

        return ordered.ThenBy(file => file.Id);
    }
}
