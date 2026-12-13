using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace FileUploaderServer.Context;

public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            ApplicationName = typeof(AppDbContext).Assembly.GetName().Name,
            ContentRootPath = Path.GetDirectoryName(typeof(AppDbContext).Assembly.Location)
        });

        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseMySQL(AppDbContext.GetRequiredConnectionString(builder.Configuration))
            .Options;

        return new AppDbContext(options);
    }
}
