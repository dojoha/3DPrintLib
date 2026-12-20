using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class PrintJobTimesAndError : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "ErrorCode",
                table: "PrintJobs",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAtUtc",
                table: "PrintJobs",
                type: "datetime(6)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ErrorCode",
                table: "PrintJobs");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                table: "PrintJobs");
        }
    }
}
