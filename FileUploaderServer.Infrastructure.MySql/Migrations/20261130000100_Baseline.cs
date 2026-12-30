using FileUploaderServer.Infrastructure.MySql;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FileUploaderServer.Migrations;

[DbContext(typeof(MySqlAppDbContext))]
[Migration("20261130000100_Baseline")]
public sealed class Baseline : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // The previous application created these tables with two DbContexts.
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS `Users` (
                `Id` BIGINT NOT NULL AUTO_INCREMENT PRIMARY KEY,
                `UserName` LONGTEXT NOT NULL,
                `Password` LONGTEXT NOT NULL,
                `RefreshToken` LONGTEXT NULL,
                `Roles` LONGTEXT NULL,
                `Salt` LONGTEXT NOT NULL,
                `RefreshTokenExpiryTime` DATETIME(6) NULL
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """);
        migrationBuilder.Sql("""
            CREATE TABLE IF NOT EXISTS `DataFiles` (
                `id` CHAR(36) NOT NULL PRIMARY KEY,
                `name` LONGTEXT NOT NULL,
                `description` LONGTEXT NOT NULL,
                `filePath` LONGTEXT NULL,
                `uploader` LONGTEXT NULL,
                `creationDate` DATETIME(6) NULL,
                `fileType` LONGTEXT NULL,
                `isPrivate` TINYINT(1) NOT NULL
            ) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        throw new NotSupportedException("These tables may contain data from the previous application.");
}
