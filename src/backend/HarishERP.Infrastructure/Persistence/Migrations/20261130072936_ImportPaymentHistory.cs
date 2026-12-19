using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportPaymentHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "Receipts",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "InvoicePayments",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Receipts_LegacyId",
                table: "Receipts",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_InvoicePayments_LegacyId",
                table: "InvoicePayments",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Receipts_LegacyId",
                table: "Receipts");

            migrationBuilder.DropIndex(
                name: "IX_InvoicePayments_LegacyId",
                table: "InvoicePayments");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "Receipts");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "InvoicePayments");
        }
    }
}
