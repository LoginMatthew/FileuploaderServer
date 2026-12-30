using FileUploaderServer.Application.Contracts;
using FileUploaderServer.Application.Persistence;
using FileUploaderServer.Application.Services;
using FileUploaderServer.Infrastructure.Persistence;
using FileUploaderServer.Infrastructure.MySql;
using FileUploaderServer.Infrastructure.SqlServer;
using System.Security.Claims;
using System.Threading.RateLimiting;
using FileUploaderServer.Configuration;
using FileUploaderServer.Context;
using FileUploaderServer.Services;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.EventLog;

var builder = WebApplication.CreateBuilder(args);

// Local Windows accounts may lack permission to write to the system Event Log.

if (OperatingSystem.IsWindows())
    builder.Logging.AddFilter<EventLogLoggerProvider>(_ => false);

var connectionString = AppDbContext.GetRequiredConnectionString(builder.Configuration);

var jwt = builder.Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();

if (builder.Environment.IsDevelopment() && string.IsNullOrEmpty(jwt.SigningKey))
{
    var generatedKey = System.Security.Cryptography.RandomNumberGenerator.GetBytes(32);
    jwt = jwt with { SigningKey = Convert.ToBase64String(generatedKey) };
}

if (System.Text.Encoding.UTF8.GetByteCount(jwt.SigningKey ?? "") < 32)
    throw new InvalidOperationException("Configure Jwt:SigningKey with at least 32 bytes.");

var providerName = builder.Configuration["Database:Provider"]?.Trim().ToLowerInvariant() ?? "mysql";
switch (providerName)
{
    case "mysql":
        builder.Services.AddMySqlPersistence(connectionString);
        break;
    case "sqlserver":
        builder.Services.AddSqlServerPersistence(connectionString);
        break;
    default:
        throw new InvalidOperationException("Database:Provider must be mysql or sqlserver.");
}
builder.Services.AddSingleton(jwt);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<TokenService>();
builder.Services.AddSingleton<ITokenService>(provider => provider.GetRequiredService<TokenService>());
builder.Services.AddScoped<IUserRepository, UserRepository>();
builder.Services.AddScoped<IFileRepository, FileRepository>();
builder.Services.AddScoped<ISystemSettingsRepository, SystemSettingsRepository>();
builder.Services.AddScoped<IAuditRepository, AuditRepository>();
builder.Services.AddScoped<IUnitOfWork, UnitOfWork>();
builder.Services.AddScoped<AccountService>();
builder.Services.AddScoped<SessionService>();
builder.Services.AddSingleton<FileStorage>();
builder.Services.AddScoped<AuditLog>();
builder.Services.AddScoped<FileUploaderServer.Application.Services.UploadPolicy>();
builder.Services.AddScoped<AuditWriter>();
builder.Services.AddScoped<ActorAuthorization>();
builder.Services.AddScoped<FileService>();
builder.Services.AddScoped<SystemService>();
builder.Services.AddScoped<MigrationOwnership>();
builder.Services.AddSingleton<IFileStorage>(provider => provider.GetRequiredService<FileStorage>());
builder.Services.AddControllers();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];

if (allowedOrigins.Length > 0)
{
    builder.Services.AddCors(options => options.AddDefaultPolicy(policy => policy
        .WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod().AllowCredentials()));
}

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("account", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 20,
            Window = TimeSpan.FromMinutes(1)
        }));
});

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer(options =>
{
    options.MapInboundClaims = false;
    options.TokenValidationParameters = TokenService.CreateValidationParameters(jwt);
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var principal = context.Principal!;
            var id = principal.FindFirstValue("sub");

            if (!long.TryParse(id, out var userId))
            {
                context.Fail("Invalid account.");

                return;
            }

            var db = context.HttpContext.RequestServices.GetRequiredService<AppDbContext>();
            var user = await db.Users.AsNoTracking().SingleOrDefaultAsync(
                user => user.Id == userId, context.HttpContext.RequestAborted);

            if (user is null || !user.IsApproved || !context.HttpContext.RequestServices.GetRequiredService<TokenService>()
                .IsAccessSessionActive(user, principal.FindFirstValue("sid")))
            {
                context.Fail("Invalid account.");

                return;
            }

            context.Principal = new ClaimsPrincipal(new ClaimsIdentity(
                TokenService.GetClaims(user).Append(new Claim("sid", principal.FindFirstValue("sid")!)), context.Scheme.Name, "name", "role"));
        }
    };
});
builder.Services.AddAuthorization();

var app = builder.Build();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();

if (allowedOrigins.Length > 0)
    app.UseCors();

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (args.Contains("--initialize-database", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    await scope.ServiceProvider.GetRequiredService<MigrationOwnership>().RequireEfOwnershipAsync(CancellationToken.None);
    await db.Database.MigrateAsync();
    await AdminSetup.CreateAsync(db, app.Configuration);

    return;
}

await app.RunAsync();

public partial class Program { }
