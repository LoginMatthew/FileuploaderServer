using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;
using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Services;

public sealed class SessionService(IUserRepository users, IUnitOfWork work, IAuditRepository audit,
    ITokenService tokens, TimeProvider clock)
{
    public async Task<IssuedSession> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        var candidate = await users.FindByNameAsync(request.UserName.Trim().ToLowerInvariant(), ct);
        var user = candidate is null ? null : await users.FindForUpdateAsync(candidate.Id, ct);
        var valid = HashingPassword.Verify(request.Password, user?.Password ?? new string('0', 128), user?.Salt ?? new string('1', 128));

        if (user is null || !valid)
            throw new ApplicationProblem(401, "errorInvalidCredentials", "Invalid username or password.");

        if (!user.IsApproved)
            throw new ApplicationProblem(403, "errorApprovalRequired", "An administrator must approve your account before you can sign in.");

        var session = tokens.StartSession(user);
        AddAudit(user, "session.login");
        await work.SaveAsync(ct);
        await transaction.CommitAsync(ct);

        return session;
    }

    public async Task<IssuedSession> RefreshAsync(SessionCredential? credential, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        var user = await FindSessionAsync(credential, ct) ?? throw new ApplicationProblem(401);
        var session = tokens.RefreshSession(user);

        try
        {
            await work.SaveAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (RecordConflictException)
        {
            throw new ApplicationProblem(401);
        }

        return session;
    }

    public async Task RevokeAsync(SessionCredential? credential, CancellationToken ct)
    {
        await using var transaction = await work.BeginAsync(ct);
        var user = await FindSessionAsync(credential, ct);

        if (user is null)
            return;

        user.RefreshToken = null;
        user.RefreshTokenExpiryTime = null;
        AddAudit(user, "session.logout");

        try
        {
            await work.SaveAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (RecordConflictException)
        {
            throw new ApplicationProblem(409);
        }
    }

    private async Task<UserModel?> FindSessionAsync(SessionCredential? credential, CancellationToken ct)
    {
        if (credential is null)
            return null;

        var user = await users.FindForUpdateAsync(credential.UserId, ct);

        return user is { IsApproved: true } && tokens.IsActive(user, credential.Token) ? user : null;
    }

    private void AddAudit(UserModel user, string action) => audit.Add(new AuditEntry { OccurredAt = clock.GetUtcNow().UtcDateTime, ActorId = user.Id, ActorName = user.UserName, Action = action });
}
