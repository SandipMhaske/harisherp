using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ImportDeliveries : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "DeliveryPersons",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "Deliveries",
                type: "nvarchar(450)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LegacySnapshotJson",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.CreateIndex(
                name: "IX_DeliveryPersons_LegacyId",
                table: "DeliveryPersons",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Deliveries_LegacyId",
                table: "Deliveries",
                column: "LegacyId",
                unique: true,
                filter: "[LegacyId] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_DeliveryPersons_LegacyId",
                table: "DeliveryPersons");

            migrationBuilder.DropIndex(
                name: "IX_Deliveries_LegacyId",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "DeliveryPersons");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "LegacySnapshotJson",
                table: "Deliveries");
        }
    }
}
