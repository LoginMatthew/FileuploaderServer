using FileUploaderServer.Infrastructure.MySql;
using Microsoft.AspNetCore.Builder;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FileUploaderServer.Context;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<MySqlAppDbContext>
{
    public MySqlAppDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(AppDbContext).Assembly.GetName().Name,
            ContentRootPath = Path.GetDirectoryName(typeof(AppDbContext).Assembly.Location)
        });

        var connectionString = AppDbContext.GetRequiredConnectionString(builder.Configuration);
        var options = new DbContextOptionsBuilder<MySqlAppDbContext>()
            .UseMySql(connectionString, ServerVersion.AutoDetect(connectionString))
            .Options;

        return new MySqlAppDbContext(options);
    }
}
