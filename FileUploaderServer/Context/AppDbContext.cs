using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Context;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<DataFile> DataFiles => Set<DataFile>();
    public DbSet<UserModel> Users => Set<UserModel>();

    internal static string GetRequiredConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection before using the database.")
            : connectionString;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataFile>().HasIndex(file => file.OwnerId);
        modelBuilder.Entity<UserModel>().HasIndex(user => user.UserName).IsUnique();
    }
}
