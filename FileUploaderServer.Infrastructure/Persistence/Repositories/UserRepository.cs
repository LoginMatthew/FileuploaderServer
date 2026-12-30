using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.Persistence;

public sealed class UserRepository(AppDbContext db, IAccountLock accountLock) : IUserRepository
{
    public Task<UserModel?> FindByNameAsync(string name, CancellationToken ct) =>
        db.Users.SingleOrDefaultAsync(user => user.UserName.ToLower() == name, ct);

    public Task<UserModel?> FindAsync(long id, bool deleted, CancellationToken ct) =>
        db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(user => user.Id == id && (user.DeletedAt != null) == deleted, ct);

    public async Task<UserModel?> FindForUpdateAsync(long id, CancellationToken ct)
    {
        await accountLock.AcquireAsync(id, ct);
        var user = await db.Users.SingleOrDefaultAsync(user => user.Id == id, ct);

        if (user is not null)
            await db.Entry(user).ReloadAsync(ct);

        return user;
    }

    public Task<bool> IsNameReservedAsync(string name, CancellationToken ct) =>
        db.Users.IgnoreQueryFilters().AnyAsync(user => user.UserName.ToLower() == name, ct);
    public Task<bool> IsEmailReservedAsync(string email, CancellationToken ct) =>
        db.Users.IgnoreQueryFilters().AnyAsync(user => user.Email == email, ct);
    public void Add(UserModel user) => db.Users.Add(user);

    public async Task<PageResult<UserModel>> ListAsync(PageRequest pageRequest, Actor actor, CancellationToken cancellationToken)
    {
        var isAdmin = actor.IsAdmin;
        var query = pageRequest.DeletedOnly
            ? db.Users.IgnoreQueryFilters().AsNoTracking().Where(user => user.DeletedAt != null)
            : db.Users.AsNoTracking();
        var accountId = actor.Id;

        if (!isAdmin)
            query = actor.Role == AccountRoles.User
                ? query.Where(user => user.IsApproved && (user.Id == accountId || user.Roles == null || !user.Roles.Contains(AccountRoles.Administrator)))
                : query.Where(user => user.Id == accountId);

        if (PageQueries.SearchTerm(pageRequest) is { } search)
            query = query.Where(user => user.UserName.ToLower().Contains(search)
                || (user.DisplayName != null && user.DisplayName.ToLower().Contains(search)));
        var filter = pageRequest.SelectedType?.Trim();

        if (string.Equals(filter, "All (Guest + User + Admin)", StringComparison.OrdinalIgnoreCase))
            filter = "All";

        if (isAdmin && string.Equals(filter, "Pending", StringComparison.OrdinalIgnoreCase))
            query = query.Where(user => !user.IsApproved);
        else if (isAdmin && AccountRoles.IsValid(filter ?? ""))
            query = filter == AccountRoles.User
                ? query.Where(user => user.Roles != null && user.Roles.Contains(AccountRoles.User) && !user.Roles.Contains(AccountRoles.Administrator))
                : query.Where(user => user.Roles != null && user.Roles.Contains(filter!));

        return await PageQueries.ReadAsync(query, UserListQuery.Sort(query, pageRequest, isAdmin), pageRequest, user => user, cancellationToken);
    }
}
