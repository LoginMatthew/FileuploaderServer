using FileUploaderServer.Context;
using FileUploaderServer.Models;
using Microsoft.EntityFrameworkCore;

namespace FileUploaderServer.Infrastructure.SqlServer;

public sealed class SqlServerAppDbContext(DbContextOptions<SqlServerAppDbContext> options) : AppDbContext(options)
{
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.UseIdentityColumns();
        builder.UseCollation("Latin1_General_100_CI_AI_SC");
        builder.Entity<UserModel>().HasIndex(user => user.Email).HasFilter("[Email] IS NOT NULL");

        foreach (var entity in builder.Model.GetEntityTypes())
        {
            foreach (var property in entity.GetProperties())
            {
                if (property.ClrType == typeof(DateTime) || property.ClrType == typeof(DateTime?))
                    property.SetColumnType("datetime2(6)");

                if (property.ClrType == typeof(string))
                    property.SetCollation("Latin1_General_100_CI_AI_SC");
            }
        }
    }
}
