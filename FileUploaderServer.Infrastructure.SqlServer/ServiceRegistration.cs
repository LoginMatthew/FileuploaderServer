using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FileUploaderServer.Infrastructure.SqlServer;

public static class ServiceRegistration
{
    public static IServiceCollection AddSqlServerPersistence(this IServiceCollection services, string connectionString)
    {
        services.AddDbContext<SqlServerAppDbContext>(options => options.UseSqlServer(connectionString,
            provider => provider.MigrationsAssembly(typeof(SqlServerAppDbContext).Assembly.FullName)));
        services.AddScoped<AppDbContext>(provider => provider.GetRequiredService<SqlServerAppDbContext>());
        services.AddSingleton<IDatabaseErrors, SqlServerDatabaseErrors>();
        services.AddScoped<IAccountLock, SqlServerAccountLock>();
        services.AddScoped<IDatabaseCatalog, SqlServerDatabaseCatalog>();

        return services;
    }
}
