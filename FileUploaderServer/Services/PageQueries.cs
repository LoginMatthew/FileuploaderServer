using System.Linq.Expressions;
using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Services;

public static class PageQueries
{
    internal static IOrderedQueryable<TEntity> OrderBy<TEntity, TKey>(IQueryable<TEntity> source,
        Expression<Func<TEntity, TKey>> key, bool descending) =>
        descending ? source.OrderByDescending(key) : source.OrderBy(key);

    internal static string? SearchTerm(PageRequest request) =>
        string.IsNullOrWhiteSpace(request.FilterNameSearch) ? null : request.FilterNameSearch.Trim().ToLowerInvariant();

    public static async Task<PageResult<TResult>> ReadAsync<TEntity, TResult>(
        IQueryable<TEntity> source, IOrderedQueryable<TEntity> ordered, PageRequest request,
        Func<TEntity, TResult> map, CancellationToken cancellationToken)
    {
        var count = await source.CountAsync(cancellationToken);
        var items = await ordered.Skip(request.Page * request.PageSize)
            .Take(request.PageSize).ToListAsync(cancellationToken);

        var summary = new PageSummary(count, (int)Math.Ceiling((double)count / request.PageSize), request.Page);

        return new PageResult<TResult>(summary, items.Select(map).ToArray());
    }
}
