using FileUploaderServer.Infrastructure.MySql;
using FileUploaderServer.Infrastructure.SqlServer;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Xunit;

namespace FileUploaderServer.IntegrationTests;

public sealed class ProviderModelTests
{
    [Theory]
    [InlineData("8.0.36-mysql")]
    [InlineData("10.4.27-mariadb")]
    public void MySqlMigrationScriptPreservesIdentityAndFileIds(string version)
    {
        using var db = CreateMySqlContext(ServerVersion.Parse(version));
        var sql = db.GetService<IMigrator>().GenerateScript();
        Assert.Contains("AUTO_INCREMENT", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("CHAR(36)", sql, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("utf8mb4", sql);
        Assert.Contains("ConfigureUploadSizeLimits", sql);
    }

    private static MySqlAppDbContext CreateMySqlContext(ServerVersion version) =>
        new(new DbContextOptionsBuilder<MySqlAppDbContext>()
            .UseMySql("Server=127.0.0.1;Database=metadata_only;User ID=unused;Password=unused;", version).Options);

    [Fact]
    public void MySqlMigrationIdsArePreservedAfterMovingAssemblies()
    {
        using var db = CreateMySqlContext(new MariaDbServerVersion(new Version(10, 4, 27)));
        var ids = db.Database.GetMigrations().ToArray();

        Assert.Equal(6, ids.Length);
        Assert.Equal("20261130000100_Baseline", ids[0]);
        Assert.Equal("20261217080552_ConfigureUploadSizeLimits", ids[^1]);
    }

    [Fact]
    public void SqlServerModelUsesUnicodeGuidAndFilteredEmailIndex()
    {
        using var db = new SqlServerAppDbContext(new DbContextOptionsBuilder<SqlServerAppDbContext>()
            .UseSqlServer("Server=.\\SQLEXPRESS;Database=metadata_only;Integrated Security=True;").Options);
        var script = db.Database.GenerateCreateScript();

        Assert.Contains("uniqueidentifier", script);
        Assert.Contains("nvarchar(100)", script);
        Assert.Contains("datetime2(6)", script);
        Assert.Contains("WHERE [Email] IS NOT NULL", script);
        Assert.Contains("Latin1_General_100_CI_AI_SC", script);
        Assert.Single(db.Database.GetMigrations());
    }
}
