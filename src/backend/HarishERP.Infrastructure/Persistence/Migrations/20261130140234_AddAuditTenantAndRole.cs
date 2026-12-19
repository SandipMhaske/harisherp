using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditTenantAndRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Role",
                table: "AuditLogs",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "AuditLogs",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Role",
                table: "AuditLogs");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "AuditLogs");
        }
    }
}
