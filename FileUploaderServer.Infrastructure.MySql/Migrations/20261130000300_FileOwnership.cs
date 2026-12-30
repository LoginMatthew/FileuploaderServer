using FileUploaderServer.Infrastructure.MySql;
using FileUploaderServer.Context;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace FileUploaderServer.Migrations;

[DbContext(typeof(MySqlAppDbContext))]
[Migration("20261130000300_FileOwnership")]
public sealed class FileOwnership : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            ALTER TABLE `DataFiles`
                ADD COLUMN `ownerId` BIGINT NULL,
                ADD INDEX `IX_DataFiles_ownerId` (`ownerId`);
            """);
        migrationBuilder.Sql("""
            UPDATE `DataFiles` AS file
            INNER JOIN `Users` AS account
                ON CONVERT(file.`uploader` USING utf8mb4) COLLATE utf8mb4_bin =
                   CONVERT(LOWER(account.`UserName`) USING utf8mb4) COLLATE utf8mb4_bin
                OR CONVERT(file.`uploader` USING utf8mb4) COLLATE utf8mb4_bin =
                   CONVERT(account.`UserName` USING utf8mb4) COLLATE utf8mb4_bin
            SET file.`ownerId` = account.`Id`;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("""
            ALTER TABLE `DataFiles` DROP INDEX `IX_DataFiles_ownerId`, DROP COLUMN `ownerId`;
            """);
}
