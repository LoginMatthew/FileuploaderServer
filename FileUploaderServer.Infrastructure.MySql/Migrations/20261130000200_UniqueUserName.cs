using FileUploaderServer.Infrastructure.MySql;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FileUploaderServer.Migrations;

[DbContext(typeof(MySqlAppDbContext))]
[Migration("20261130000200_UniqueUserName")]
public sealed class UniqueUserName : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE `Users`
                MODIFY COLUMN `UserName` VARCHAR(100) CHARACTER SET utf8mb4 COLLATE utf8mb4_unicode_ci NOT NULL,
                ADD UNIQUE INDEX `IX_Users_UserName` (`UserName`);
            """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE `Users`
                DROP INDEX `IX_Users_UserName`,
                MODIFY COLUMN `UserName` LONGTEXT NOT NULL;
            """);
}
