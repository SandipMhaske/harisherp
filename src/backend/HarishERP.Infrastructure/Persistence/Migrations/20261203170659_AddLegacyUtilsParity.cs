using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLegacyUtilsParity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "ExchangeRate",
                table: "Invoices",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 1m);

            migrationBuilder.AddColumn<string>(
                name: "BatchAllocationsJson",
                table: "InvoiceItems",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Group",
                table: "Clients",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Other");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ExchangeRate",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "BatchAllocationsJson",
                table: "InvoiceItems");

            migrationBuilder.DropColumn(
                name: "Group",
                table: "Clients");
        }
    }
}
