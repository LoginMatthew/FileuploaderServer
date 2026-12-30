using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FileUploaderServer.Infrastructure.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class SqlServerBaseline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AuditEntries",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OccurredAt = table.Column<DateTime>(type: "datetime2(6)", nullable: false),
                    ActorId = table.Column<long>(type: "bigint", nullable: true),
                    ActorName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    Action = table.Column<string>(type: "nvarchar(40)", maxLength: 40, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    Target = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    FileCount = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AuditEntries", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DataFiles",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ownerId = table.Column<long>(type: "bigint", nullable: true),
                    name = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    description = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    filePath = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    uploader = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    creationDate = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    fileType = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    isPrivate = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DataFiles", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    Announcement = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    BlockedExtensions = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    HourlyUploadLimit = table.Column<int>(type: "int", nullable: false),
                    DailyUploadLimit = table.Column<int>(type: "int", nullable: false),
                    MaxFileSizeMiB = table.Column<int>(type: "int", nullable: false, defaultValue: 25),
                    MaxBatchSizeMiB = table.Column<int>(type: "int", nullable: false, defaultValue: 100)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Users",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    CreatedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    DeletedAt = table.Column<DateTime>(type: "datetime2(6)", nullable: true),
                    UserName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    Email = table.Column<string>(type: "nvarchar(254)", maxLength: 254, nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    DisplayName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    BirthName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    Language = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    Theme = table.Column<string>(type: "nvarchar(5)", maxLength: 5, nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    IsApproved = table.Column<bool>(type: "bit", nullable: false),
                    Password = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    Roles = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    Salt = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_CI_AI_SC"),
                    RefreshToken = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_CI_AI_SC"),
                    RefreshTokenExpiryTime = table.Column<DateTime>(type: "datetime2(6)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Users", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "SystemSettings",
                columns: new[] { "Id", "Announcement", "BlockedExtensions", "CreatedAt", "DailyUploadLimit", "HourlyUploadLimit", "MaxBatchSizeMiB", "MaxFileSizeMiB", "UpdatedAt" },
                values: new object[] { 1, "", "", null, 0, 0, 100, 25, null });

            migrationBuilder.CreateIndex(
                name: "IX_AuditEntries_ActorId_Action_OccurredAt",
                table: "AuditEntries",
                columns: new[] { "ActorId", "Action", "OccurredAt" });

            migrationBuilder.CreateIndex(
                name: "IX_DataFiles_ownerId",
                table: "DataFiles",
                column: "ownerId");

            migrationBuilder.CreateIndex(
                name: "IX_Users_Email",
                table: "Users",
                column: "Email",
                unique: true,
                filter: "[Email] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Users_UserName",
                table: "Users",
                column: "UserName",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder) =>
            throw new NotSupportedException("The initial schema may contain user data; automatic downgrade is disabled.");
    }
}
