using Microsoft.Extensions.Configuration;
using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Context;

public class AppDbContext : DbContext
{
    protected AppDbContext(DbContextOptions options) : base(options) { }

    public DbSet<DataFile> DataFiles => Set<DataFile>();
    public DbSet<UserModel> Users => Set<UserModel>();

    public DbSet<AuditEntry> AuditEntries => Set<AuditEntry>();
    public DbSet<SystemSettings> SystemSettings => Set<SystemSettings>();

    public static string GetRequiredConnectionString(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");

        return string.IsNullOrWhiteSpace(connectionString)
            ? throw new InvalidOperationException("Configure ConnectionStrings:DefaultConnection before using the database.")
            : connectionString;
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ConfigureEntityMappings(modelBuilder);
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

    private static void ConfigureEntityMappings(ModelBuilder builder)
    {
        builder.Entity<DataFile>().Property(value => value.Id).HasColumnName("id");
        builder.Entity<DataFile>().Property(value => value.OwnerId).HasColumnName("ownerId");
        builder.Entity<DataFile>().Property(value => value.Name).HasColumnName("name");
        builder.Entity<DataFile>().Property(value => value.Description).HasColumnName("description");
        builder.Entity<DataFile>().Property(value => value.FilePath).HasColumnName("filePath");
        builder.Entity<DataFile>().Property(value => value.Uploader).HasColumnName("uploader");
        builder.Entity<DataFile>().Property(value => value.CreationDate).HasColumnName("creationDate");
        builder.Entity<DataFile>().Property(value => value.DeletedAt).IsConcurrencyToken();
        builder.Entity<DataFile>().Property(value => value.FileType).HasColumnName("fileType");
        builder.Entity<DataFile>().Property(value => value.IsPrivate).HasColumnName("isPrivate");
        builder.Entity<UserModel>().Property(value => value.DeletedAt).IsConcurrencyToken();
        builder.Entity<UserModel>().Property(value => value.UserName).HasMaxLength(100);
        builder.Entity<UserModel>().Property(value => value.Email).HasMaxLength(254);
        builder.Entity<UserModel>().Property(value => value.DisplayName).HasMaxLength(100);
        builder.Entity<UserModel>().Property(value => value.BirthName).HasMaxLength(100);
        builder.Entity<UserModel>().Property(value => value.Language).HasMaxLength(2);
        builder.Entity<UserModel>().Property(value => value.Theme).HasMaxLength(5);
        builder.Entity<UserModel>().Property(value => value.RefreshToken).IsConcurrencyToken();
        builder.Entity<AuditEntry>().Property(value => value.ActorName).HasMaxLength(100);
        builder.Entity<AuditEntry>().Property(value => value.Action).HasMaxLength(40);
        builder.Entity<AuditEntry>().Property(value => value.Target).HasMaxLength(100);
        builder.Entity<SystemSettings>().Property(value => value.Id).ValueGeneratedNever();
        builder.Entity<SystemSettings>().Property(value => value.Announcement).HasMaxLength(500);
        builder.Entity<SystemSettings>().Property(value => value.BlockedExtensions).HasMaxLength(500);
    }

}
