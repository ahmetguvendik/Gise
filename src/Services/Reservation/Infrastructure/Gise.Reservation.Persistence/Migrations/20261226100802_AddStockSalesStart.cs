using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Gise.Reservation.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddStockSalesStart : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "sales_starts_at",
                table: "event_stocks",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "sales_starts_at",
                table: "event_stocks");
        }
    }
}
