using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrintUsage : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Copies",
                table: "PrintJobs",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<string>(
                name: "ExternalKey",
                table: "PrintJobs",
                type: "varchar(250)",
                maxLength: 250,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "PrintTimeSeconds",
                table: "PrintJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Source",
                table: "PrintJobs",
                type: "varchar(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Manual")
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAtUtc",
                table: "PrintJobs",
                type: "datetime(6)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "WastePercent",
                table: "PrintJobs",
                type: "decimal(5,2)",
                precision: 5,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.CreateTable(
                name: "PrintJobUsages",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    JobId = table.Column<Guid>(type: "char(36)", nullable: false, collation: "ascii_general_ci"),
                    Slot = table.Column<int>(type: "int", nullable: false),
                    Material = table.Column<string>(type: "varchar(40)", maxLength: 40, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    ColorHex = table.Column<string>(type: "varchar(9)", maxLength: 9, nullable: false)
                        .Annotation("MySql:CharSet", "utf8mb4"),
                    SpoolId = table.Column<Guid>(type: "char(36)", nullable: true, collation: "ascii_general_ci"),
                    PerCopyMillimetres = table.Column<decimal>(type: "decimal(12,2)", precision: 12, scale: 2, nullable: false),
                    PerCopyGrams = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    ExtraGrams = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    PerCopyCost = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                    Deviates = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    BookedGrams = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    Cost = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PrintJobUsages", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PrintJobUsages_PrintJobs_JobId",
                        column: x => x.JobId,
                        principalTable: "PrintJobs",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PrintJobUsages_Spools_SpoolId",
                        column: x => x.SpoolId,
                        principalTable: "Spools",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                })
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobs_OwnerId_ExternalKey",
                table: "PrintJobs",
                columns: new[] { "OwnerId", "ExternalKey" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobUsages_JobId",
                table: "PrintJobUsages",
                column: "JobId");

            migrationBuilder.CreateIndex(
                name: "IX_PrintJobUsages_SpoolId",
                table: "PrintJobUsages",
                column: "SpoolId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "PrintJobUsages");

            migrationBuilder.DropIndex(
                name: "IX_PrintJobs_OwnerId_ExternalKey",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Copies",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "ExternalKey",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "PrintTimeSeconds",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "Source",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "WastePercent",
                table: "PrintJobs");
        }
    }
}
