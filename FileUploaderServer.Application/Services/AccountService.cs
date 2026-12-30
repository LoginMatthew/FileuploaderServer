using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;
using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Services;

public sealed class AccountService(IUserRepository users, IUnitOfWork work, IAuditRepository audit, TimeProvider clock, ActorAuthorization authorization)
{
    public static UserResponse ToResponse(UserModel user, bool details) => new(user.Id, user.UserName, details ? AccountRoles.Normalize(user.Roles) : null, user.DisplayName, details ? user.IsApproved : null, details ? user.CreatedAt : null, details ? user.UpdatedAt : null, details ? user.DeletedAt : null);

    public async Task<UserResponse> RegisterAsync(RegistrationRequest request, Actor? actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);

        if (actor is not null)
            actor = await authorization.RequireAsync(actor, ct);

        var name = request.UserName.Trim();

        if (name.Length == 0)
            throw new ApplicationProblem(400, "errorUsernameRequired", "Username is required.");

        var role = request.Role ?? AccountRoles.Guest;

        if (!AccountRoles.IsValid(role))
            throw new ApplicationProblem(400, "errorRole", "Unknown role.");

        if (role != AccountRoles.Guest && actor?.IsAdmin != true)
            throw new ApplicationProblem(403);

        if (await users.IsNameReservedAsync(name.ToLowerInvariant(), ct))
            throw new ApplicationProblem(409, "errorUsernameTaken", "This username is already registered.");

        var email = request.Email.Trim().ToLowerInvariant();

        if (await users.IsEmailReservedAsync(email, ct))
            throw new ApplicationProblem(409, "errorEmailTaken", "This email address is already registered.");

        var hash = HashingPassword.Hash(request.Password, out var salt);
        var user = new UserModel { UserName = name, Email = email, Password = hash, Salt = salt, Roles = role,
            IsApproved = actor?.IsAdmin == true, CreatedAt = clock.GetUtcNow().UtcDateTime };
        users.Add(user);
        AddAudit(actor, "account.registered", name);

        try
        {
            await work.SaveAsync(ct);
        }
        catch (DuplicateRecordException)
        {
            work.DiscardChanges();

            if (await users.IsNameReservedAsync(name.ToLowerInvariant(), ct))
                throw new ApplicationProblem(409, "errorUsernameTaken", "This username is already registered.");

            throw new ApplicationProblem(409, "errorEmailTaken", "This email address is already registered.");
        }
        await transaction.CommitAsync(ct);

        return ToResponse(user, true);
    }

    public async Task<PageResult<UserResponse>> ListAsync(PageRequest request, Actor actor, CancellationToken ct)
    {
        if (request.DeletedOnly && !actor.IsAdmin)
            throw new ApplicationProblem(403);

        var page = await users.ListAsync(request, actor, ct);

        return new(page.Summary, page.ListOfData.Select(user => ToResponse(user, actor.IsAdmin || user.Id == actor.Id)).ToArray());
    }

    public async Task<ProfileResponse> ProfileAsync(Actor actor, CancellationToken ct)
    {
        var user = await RequireAsync(actor.Id, false, ct);

        return new(user.Id, user.UserName, AccountRoles.Normalize(user.Roles), user.Email, user.DisplayName,
            user.BirthName, user.Language, user.Theme);
    }

    public async Task UpdateProfileAsync(UpdateProfileRequest request, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct);
        var user = await RequireAsync(actor.Id, false, ct);
        user.DisplayName = string.IsNullOrWhiteSpace(request.DisplayName) ? null : request.DisplayName.Trim();
        user.BirthName = string.IsNullOrWhiteSpace(request.BirthName) ? null : request.BirthName.Trim();
        user.Language = request.Language;
        user.Theme = request.Theme;
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        AddAudit(actor, "account.profile.updated", user.Id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task ApproveAsync(long id, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true, targetId: id);
        var user = await RequireAsync(id, false, ct);

        if (user.IsApproved)
            return;

        user.IsApproved = true;
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        AddAudit(actor, "account.approved", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task UpdateAsync(long id, UpdateUserRequest request, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true, targetId: id);
        var user = await RequireAsync(id, false, ct);
        var current = AccountRoles.Normalize(user.Roles);
        var changed = request.Role is not null && request.Role != current;

        if (changed)
        {
            if (!AccountRoles.IsValid(request.Role!))
                throw new ApplicationProblem(400, "errorRole", "Unknown role.");

            if (id == actor.Id)
                throw new ApplicationProblem(403);

            user.Roles = request.Role;
        }

        if (request.NewPassword is not null) { user.Password = HashingPassword.Hash(request.NewPassword, out var salt);
        user.Salt = salt; }

        if (changed || request.NewPassword is not null) { user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null; }
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        AddAudit(actor, "account.updated", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task DeleteAsync(long id, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true, targetId: id);

        if (id == actor.Id)
            throw new ApplicationProblem(400, "errorOwnAccount", "You cannot delete your own account.");

        var user = await RequireAsync(id, false, ct);
        user.DeletedAt = user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        AddAudit(actor, "account.deleted", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    public async Task RestoreAsync(long id, Actor actor, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        actor = await authorization.RequireAsync(actor, ct, administrator: true, targetId: id);
        var user = await RequireAsync(id, true, ct);
        user.DeletedAt = null;
        user.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        AddAudit(actor, "account.restored", id.ToString());
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);
    }

    private async Task<UserModel> RequireAsync(long id, bool deleted, CancellationToken ct) =>
        await users.FindAsync(id, deleted, ct) ?? throw new ApplicationProblem(404);
    private void AddAudit(Actor? actor, string action, string? target) => audit.Add(new AuditEntry { OccurredAt = clock.GetUtcNow().UtcDateTime, ActorId = actor?.Id, ActorName = actor?.Name, Action = action, Target = target });
}
