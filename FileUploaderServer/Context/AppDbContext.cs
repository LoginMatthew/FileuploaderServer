using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Context;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<DataFile> DataFiles => Set<DataFile>();
    public DbSet<UserModel> Users => Set<UserModel>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();

    internal static string GetRequiredConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection before using the database.")
            : connectionString;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<DataFile>().HasQueryFilter(file => file.DeletedAt == null);
        modelBuilder.Entity<UserModel>().HasQueryFilter(user => user.DeletedAt == null);
        modelBuilder.Entity<DataFile>().HasIndex(file => file.OwnerId);
        modelBuilder.Entity<UserModel>().HasIndex(user => user.UserName).IsUnique();
        modelBuilder.Entity<UserModel>().HasIndex(user => user.Email).IsUnique();
        modelBuilder.Entity<AuditEntry>().HasIndex(entry => new { entry.ActorId, entry.Action, entry.OccurredAt });
        var settings = modelBuilder.Entity<SystemSettings>();
        settings.Property(item => item.MaxFileSizeMiB).HasDefaultValue(UploadSizeLimits.HardMaxFileMiB).IsConcurrencyToken();
        settings.Property(item => item.MaxBatchSizeMiB).HasDefaultValue(UploadSizeLimits.HardMaxBatchMiB).IsConcurrencyToken();
        settings.HasData(new SystemSettings());
    }
}
