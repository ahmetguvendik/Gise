using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gise.Catalog.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddVenueGeometry : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "type",
                table: "venues",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Hall");

            migrationBuilder.AddColumn<int>(
                name: "level",
                table: "sections",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "zone",
                table: "sections",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Center");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "type",
                table: "venues");

            migrationBuilder.DropColumn(
                name: "level",
                table: "sections");

            migrationBuilder.DropColumn(
                name: "zone",
                table: "sections");
        }
    }
}
