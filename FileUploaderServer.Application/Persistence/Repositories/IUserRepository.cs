using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Models;

namespace FileUploaderServer.Application.Persistence;

public interface IUserRepository
{
    Task<UserModel?> FindByNameAsync(string normalizedName, CancellationToken cancellationToken);
    Task<UserModel?> FindAsync(long id, bool deleted, CancellationToken cancellationToken);
    Task<UserModel?> FindForUpdateAsync(long id, CancellationToken cancellationToken);
    Task<bool> IsNameReservedAsync(string normalizedName, CancellationToken cancellationToken);
    Task<bool> IsEmailReservedAsync(string email, CancellationToken cancellationToken);
    Task<PageResult<UserModel>> ListAsync(PageRequest request, Actor actor, CancellationToken cancellationToken);
    void Add(UserModel user);
}
