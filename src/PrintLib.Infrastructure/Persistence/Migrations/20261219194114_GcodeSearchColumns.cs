using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace PrintLib.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class GcodeSearchColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Material",
                table: "Files",
                type: "varchar(100)",
                maxLength: 100,
                nullable: true)
                .Annotation("MySql:CharSet", "utf8mb4");

            migrationBuilder.AddColumn<int>(
                name: "PrintSeconds",
                table: "Files",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SizeX",
                table: "Files",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SizeY",
                table: "Files",
                type: "double",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "SizeZ",
                table: "Files",
                type: "double",
                nullable: true);

            // The new columns are copies of values that were only kept inside the JSON columns so far.
            migrationBuilder.Sql(
                "UPDATE `Files` SET `SizeX` = CAST(JSON_VALUE(`Dimensions`, '$.x') AS DOUBLE), "
                + "`SizeY` = CAST(JSON_VALUE(`Dimensions`, '$.y') AS DOUBLE), "
                + "`SizeZ` = CAST(JSON_VALUE(`Dimensions`, '$.z') AS DOUBLE) "
                + "WHERE JSON_VALID(`Dimensions`) AND JSON_VALUE(`Dimensions`, '$.x') IS NOT NULL");
            migrationBuilder.Sql(
                "UPDATE `Files` SET `Material` = LEFT(JSON_VALUE(`PrintSettings`, '$.material'), 100) "
                + "WHERE JSON_VALID(`PrintSettings`) AND JSON_VALUE(`PrintSettings`, '$.material') IS NOT NULL "
                + "AND JSON_VALUE(`PrintSettings`, '$.material') <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Material",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "PrintSeconds",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "SizeX",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "SizeY",
                table: "Files");

            migrationBuilder.DropColumn(
                name: "SizeZ",
                table: "Files");
        }
    }
}
