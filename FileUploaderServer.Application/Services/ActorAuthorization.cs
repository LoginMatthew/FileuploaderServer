using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Models;
using FileUploaderServer.Services;

namespace FileUploaderServer.Application.Services;

public sealed class ActorAuthorization(IUserRepository users, ITokenService tokens)
{
    // Call inside the operation's transaction. Account locks precede file/settings locks.
    public async Task<Actor> RequireAsync(Actor actor, CancellationToken cancellationToken, bool administrator = false, bool uploader = false, long? targetId = null)
    {
        // Multi-account mutations always acquire account locks in ascending ID order.
        foreach (var id in new[] { actor.Id, targetId ?? actor.Id }.Distinct().Order())
            await users.FindForUpdateAsync(id, cancellationToken);

        var user = await users.FindForUpdateAsync(actor.Id, cancellationToken);

        if (user is null || !user.IsApproved || !tokens.IsAccessSessionActive(user, actor.SessionId))
            throw new ApplicationProblem(401);

        var current = actor with { Name = user.UserName, Role = AccountRoles.Normalize(user.Roles) };

        if ((administrator && !current.IsAdmin) || (uploader && !current.CanUpload))
            throw new ApplicationProblem(403);

        return current;
    }
}
