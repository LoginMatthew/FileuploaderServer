using FileUploaderServer.Models;

namespace FileUploaderServer.Services;

internal static class AuditListQuery
{
    internal static IQueryable<AuditEntry> Filter(IQueryable<AuditEntry> entries, AuditPageRequest page)
    {
        if (PageQueries.SearchTerm(page) is not { } search)
            return entries;

        var actions = page.ActionMatches;

        return entries.Where(entry => (entry.ActorName != null && entry.ActorName.ToLower().Contains(search))
            || entry.Action.ToLower().Contains(search)
            || (actions.Length > 0 && actions.Contains(entry.Action))
            || (entry.Target != null && entry.Target.ToLower().Contains(search)));
    }

    internal static IOrderedQueryable<AuditEntry> Sort(IQueryable<AuditEntry> entries, PageRequest page)
    {
        var descending = page.IsDescendingOrder ?? true;
        var ordered = page.SortBy?.Trim().ToLowerInvariant() switch
        {
            "time" => PageQueries.OrderBy(entries, entry => entry.OccurredAt, descending),
            "actor" => PageQueries.OrderBy(entries, entry => entry.ActorName, descending),
            "action" => PageQueries.OrderBy(entries, entry => entry.Action, descending),
            "target" => PageQueries.OrderBy(entries, entry => entry.Target, descending),
            "files" => PageQueries.OrderBy(entries, entry => entry.FileCount, descending),
            _ => PageQueries.OrderBy(entries, entry => entry.Id, descending)
        };

        return descending ? ordered.ThenByDescending(entry => entry.Id) : ordered.ThenBy(entry => entry.Id);
    }
}
