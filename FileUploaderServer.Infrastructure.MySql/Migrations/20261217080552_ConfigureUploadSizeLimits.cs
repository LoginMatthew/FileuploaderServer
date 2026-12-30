using FileUploaderServer.Infrastructure.MySql;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FileUploaderServer.Migrations
{
    /// <inheritdoc />
    public partial class ConfigureUploadSizeLimits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "MaxBatchSizeMiB",
                table: "SystemSettings",
                type: "int",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<int>(
                name: "MaxFileSizeMiB",
                table: "SystemSettings",
                type: "int",
                nullable: false,
                defaultValue: 25);

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MaxBatchSizeMiB",
                table: "SystemSettings");

            migrationBuilder.DropColumn(
                name: "MaxFileSizeMiB",
                table: "SystemSettings");
        }
    }
}
