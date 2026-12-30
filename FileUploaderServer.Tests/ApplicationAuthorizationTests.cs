using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Application.Services;
using FileUploaderServer.Models;
using FileUploaderServer.Services;
using Xunit;

namespace FileUploaderServer.Tests;

public sealed class ApplicationAuthorizationTests
{
    [Fact]
    public async Task MutationsUseCurrentRoleAndAcquireAccountLocksInIdOrder()
    {
        var users = new Users(new UserModel { Id = 10, UserName = "admin", Roles = "Guest", IsApproved = true });
        var authorization = new ActorAuthorization(users, new Tokens());

        var error = await Assert.ThrowsAsync<ApplicationProblem>(() => authorization.RequireAsync(
            new Actor(10, "admin", "Administrator", "active"), CancellationToken.None,
            administrator: true, targetId: 2));

        Assert.Equal(403, error.Status);
        Assert.Equal(new long[] { 2, 10, 10 }, users.Locked);
    }

    [Fact]
    public async Task RevokedAccessSessionCannotMutateState()
    {
        var users = new Users(new UserModel { Id = 1, UserName = "member", Roles = "User", IsApproved = true });
        var authorization = new ActorAuthorization(users, new Tokens());

        var error = await Assert.ThrowsAsync<ApplicationProblem>(() => authorization.RequireAsync(
            new Actor(1, "member", "User", "revoked"), CancellationToken.None, uploader: true));

        Assert.Equal(401, error.Status);
    }

    [Fact]
    public async Task EfInitializationRefusesAlembicOwnership()
    {
        var guard = new MigrationOwnership(new Catalog());

        await Assert.ThrowsAsync<InvalidOperationException>(() => guard.RequireEfOwnershipAsync(CancellationToken.None));
    }

    private sealed class Catalog : IDatabaseCatalog
    {
        public Task<IReadOnlySet<string>> TableNamesAsync(CancellationToken ct) => Task.FromResult<IReadOnlySet<string>>( new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "Users", "alembic_version" });
    }

    private sealed class Users(UserModel user) : IUserRepository
    {
        public List<long> Locked { get; } = [];
        public Task<UserModel?> FindForUpdateAsync(long id, CancellationToken ct)
        {
            Locked.Add(id);

            return Task.FromResult<UserModel?>(id == user.Id ? user : null);
        }

        public Task<UserModel?> FindAsync(long id, bool deleted, CancellationToken ct) => throw new NotSupportedException();
        public Task<UserModel?> FindByNameAsync(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsNameReservedAsync(string name, CancellationToken ct) => throw new NotSupportedException();
        public Task<bool> IsEmailReservedAsync(string email, CancellationToken ct) => throw new NotSupportedException();
        public Task<PageResult<UserModel>> ListAsync(PageRequest request, Actor actor, CancellationToken ct) => throw new NotSupportedException();
        public void Add(UserModel value) => throw new NotSupportedException();
    }

    private sealed class Tokens : ITokenService
    {
        public bool IsAccessSessionActive(UserModel user, string? identifier) => identifier == "active";
        public bool IsActive(UserModel user, string token) => throw new NotSupportedException();
        public IssuedSession StartSession(UserModel user) => throw new NotSupportedException();
        public IssuedSession RefreshSession(UserModel user) => throw new NotSupportedException();
    }
}
