using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemovePrinting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Only the finished prints stay as the history of a model; jobs of the slicer that were never
            // finished, undone or waiting for a review have no meaning without the printer connection.
            migrationBuilder.Sql("DELETE FROM `PrintJobs` WHERE `Status` NOT IN ('Printed', 'Aborted');");

            migrationBuilder.DropTable(
                name: "PrintJobSlots");

            migrationBuilder.DropTable(
                name: "SlicerTokens");

            migrationBuilder.DropIndex(
                name: "IX_PrintJobs_Code",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Code",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "ErrorCode",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Manual",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "PrintTimeSeconds",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "ProgressPercent",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "SlicedAtUtc",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Version",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Warning",
                table: "PrintJobs");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Code",
                table: "PrintJobs",
                type: "varchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "ErrorCode",
                table: "PrintJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Manual",
                table: "PrintJobs",
                type: "tinyint(1)",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "PrintTimeSeconds",
                table: "PrintJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ProgressPercent",
                table: "PrintJobs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "SlicedAtUtc",
                table: "PrintJobs",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAtUtc",
                table: "PrintJobs",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "Version",
                table: "PrintJobs",
                type: "char(36)",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                collation: "ascii_general_ci");

            migrationBuilder.AddColumn<string>(
                name: "Warning",
                table: "PrintJobs",
                type: "varchar(2000)",
                maxLength: 2000,
                nullable: false,
                defaultValue: "")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "PrintJobSlots",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    BookedGrams = table.Column<decimal>(type: "decimal(9,1)", precision: 9, scale: 1, nullable: false),
                    ColorHex = table.Column<string>(type: "varchar(9)", maxLength: 9, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    JobId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Material = table.Column<string>(type: "varchar(50)", maxLength: 50, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    PlannedGrams = table.Column<decimal>(type: "decimal(9,2)", precision: 9, scale: 2, nullable: true),
                    PlannedMillimetres = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: true),
                    Slot = table.Column<int>(type: "int", nullable: false),
                    SpoolId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrintJobSlots", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrintJobSlots_PrintJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "PrintJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PrintJobSlots_Spools_SpoolId",
                        column: x => x.SpoolId,
                        principalTable: "Spools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "SlicerTokens",
                columns: table => new
                {
                    UserId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    TokenHash = table.Column<string>(type: "varchar(64)", maxLength: 64, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SlicerTokens", x => x.UserId);
                    table.ForeignKey(
                        name: "FK_SlicerTokens_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_Code",
                table: "PrintJobs",
                column: "Code");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobSlots_JobId",
                table: "PrintJobSlots",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobSlots_SpoolId",
                table: "PrintJobSlots",
                column: "SpoolId");

            migrationBuilder.CreateIndex(
                name: "IX_SlicerTokens_TokenHash",
                table: "SlicerTokens",
                column: "TokenHash",
                unique: true);
        }
    }
}
