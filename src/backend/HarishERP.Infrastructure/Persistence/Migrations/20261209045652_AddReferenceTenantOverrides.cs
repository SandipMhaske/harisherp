using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReferenceTenantOverrides : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UnitsOfMeasurement_Code",
                table: "UnitsOfMeasurement");

            migrationBuilder.DropIndex(
                name: "IX_ReferenceLookups_Domain_Code",
                table: "ReferenceLookups");

            migrationBuilder.DropIndex(
                name: "IX_PaymentMethods_Code",
                table: "PaymentMethods");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "UnitsOfMeasurement",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ReferenceLookups",
                type: "nvarchar(160)",
                maxLength: 160,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PaymentMethods",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.CreateIndex(
                name: "IX_UnitsOfMeasurement_Code",
                table: "UnitsOfMeasurement",
                column: "Code",
                unique: true,
                filter: "[TenantKey] IS NULL AND [Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_UnitsOfMeasurement_TenantKey_Code",
                table: "UnitsOfMeasurement",
                columns: new[] { "TenantKey", "Code" },
                unique: true,
                filter: "[TenantKey] IS NOT NULL AND [Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceLookups_Domain_Code",
                table: "ReferenceLookups",
                columns: new[] { "Domain", "Code" },
                unique: true,
                filter: "[TenantKey] IS NULL AND [Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceLookups_TenantKey_Domain_Code",
                table: "ReferenceLookups",
                columns: new[] { "TenantKey", "Domain", "Code" },
                unique: true,
                filter: "[TenantKey] IS NOT NULL AND [Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_Code",
                table: "PaymentMethods",
                column: "Code",
                unique: true,
                filter: "[TenantKey] IS NULL AND [Code] <> ''");

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_TenantKey_Code",
                table: "PaymentMethods",
                columns: new[] { "TenantKey", "Code" },
                unique: true,
                filter: "[TenantKey] IS NOT NULL AND [Code] <> ''");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_UnitsOfMeasurement_Code",
                table: "UnitsOfMeasurement");

            migrationBuilder.DropIndex(
                name: "IX_UnitsOfMeasurement_TenantKey_Code",
                table: "UnitsOfMeasurement");

            migrationBuilder.DropIndex(
                name: "IX_ReferenceLookups_Domain_Code",
                table: "ReferenceLookups");

            migrationBuilder.DropIndex(
                name: "IX_ReferenceLookups_TenantKey_Domain_Code",
                table: "ReferenceLookups");

            migrationBuilder.DropIndex(
                name: "IX_PaymentMethods_Code",
                table: "PaymentMethods");

            migrationBuilder.DropIndex(
                name: "IX_PaymentMethods_TenantKey_Code",
                table: "PaymentMethods");

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "UnitsOfMeasurement",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(160)",
                oldMaxLength: 160);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "ReferenceLookups",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(160)",
                oldMaxLength: 160);

            migrationBuilder.AlterColumn<string>(
                name: "Name",
                table: "PaymentMethods",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(120)",
                oldMaxLength: 120);

            migrationBuilder.CreateIndex(
                name: "IX_UnitsOfMeasurement_Code",
                table: "UnitsOfMeasurement",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ReferenceLookups_Domain_Code",
                table: "ReferenceLookups",
                columns: new[] { "Domain", "Code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PaymentMethods_Code",
                table: "PaymentMethods",
                column: "Code",
                unique: true);
        }
    }
}
