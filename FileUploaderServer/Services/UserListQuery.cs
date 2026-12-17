using FileUploaderServer.Models;

namespace FileUploaderServer.Services;

internal static class UserListQuery
{
    internal static IOrderedQueryable<UserModel> Sort(IQueryable<UserModel> users, PageRequest request, bool isAdmin)
    {
        var descending = request.IsDescendingOrder == true;
        var ordered = request.SortBy?.Trim().ToLowerInvariant() switch
        {
            "name" => PageQueries.OrderBy(users,
                user => user.DisplayName == null || user.DisplayName == "" ? user.UserName : user.DisplayName, descending),
            "role" when isAdmin => PageQueries.OrderBy(users, user =>
                (";" + (user.Roles ?? "").Replace(" ", "").ToLower() + ";").Contains(";administrator;") ? 0
                : (";" + (user.Roles ?? "").Replace(" ", "").ToLower() + ";").Contains(";user;") ? 2 : 1, descending),
            "status" when isAdmin =>
                PageQueries.OrderBy(users, user => user.DeletedAt != null ? 2 : user.IsApproved ? 1 : 0, descending),
            "updated" when isAdmin => PageQueries.OrderBy(users, user => user.UpdatedAt, descending),
            _ => PageQueries.OrderBy(users, user => user.UserName, descending)
        };

        return ordered.ThenBy(user => user.Id);
    }
}
