using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace FileUploaderServer.Infrastructure.MySql;

public static class ServiceRegistration
{
    public static IServiceCollection AddMySqlPersistence(this IServiceCollection services, string connectionString)
    {
        var serverVersion = new Lazy<ServerVersion>(() => ServerVersion.AutoDetect(connectionString));
        services.AddDbContext<MySqlAppDbContext>(options => options.UseMySql(connectionString, serverVersion.Value,
            provider => provider.MigrationsAssembly(typeof(MySqlAppDbContext).Assembly.FullName)));
        services.AddScoped<AppDbContext>(provider => provider.GetRequiredService<MySqlAppDbContext>());
        services.AddSingleton<IDatabaseErrors, MySqlDatabaseErrors>();
        services.AddScoped<IAccountLock, MySqlAccountLock>();
        services.AddScoped<IDatabaseCatalog, MySqlDatabaseCatalog>();

        return services;
    }
}
