using FileUploaderServer.Context;
using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Services;

public static class AdminSetup
{
    public static async Task CreateAsync(AppDbContext db, IConfiguration configuration)
    {
        var username = configuration["Setup:AdminUserName"]?.Trim();
        var password = configuration["Setup:AdminPassword"];

        if (string.IsNullOrEmpty(username) && string.IsNullOrEmpty(password))
            return;

        if (string.IsNullOrEmpty(username) || username.Length > 100 || password is null
            || password.Length is < 8 or > 128)
            throw new InvalidOperationException("Set a valid Setup:AdminUserName and an 8-128 character Setup:AdminPassword.");

        var normalized = username.ToLowerInvariant();
        var existing = await db.Users.IgnoreQueryFilters().SingleOrDefaultAsync(user => user.UserName.ToLower() == normalized);

        if (existing is not null)
        {
            if (existing.DeletedAt is not null)
                throw new InvalidOperationException("The configured administrator name belongs to a deleted account.");

            if (AccountRoles.Normalize(existing.Roles) != AccountRoles.Administrator)
                throw new InvalidOperationException("The configured administrator name belongs to an existing non-admin account.");

            return;
        }

        var hash = HashingPassword.Hash(password, out var salt);
        db.Users.Add(new UserModel
        {
            UserName = username,
            CreatedAt = TimeProvider.System.GetUtcNow().UtcDateTime,
            Password = hash,
            Salt = salt,
            Roles = AccountRoles.Administrator
        });
        await db.SaveChangesAsync();
    }
}
