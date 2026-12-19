using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTenantKey : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Templates",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "StockMoves",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "StatutoryRules",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Shifts",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "SalesOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "SalaryStructures",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "SalaryPayments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "SalaryComponents",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "ReturnOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "RecurringInvoices",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Receipts",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "ReceiptCommands",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "PushSubscriptions",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Purchases",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "PurchaseOrders",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Products",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "ProductBatches",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "PayrollSettlements",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "PayrollRuns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "PayrollPeriods",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Notifications",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "LeaveTypes",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "LeaveRequests",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "LeaveBalances",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "JournalLines",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "JournalEntries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Invoices",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Holidays",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "GodownStocks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Godowns",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "FinancialCommands",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Expenses",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Employees",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Designations",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Departments",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "DeliveryPersons",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Clients",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "BusinessProfiles",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Branches",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "AttendanceRecords",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "AttendanceLocks",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "ApplicationSettings",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TenantKey",
                table: "Advances",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Templates");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "StockMoves");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "StatutoryRules");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Shifts");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "SalesOrders");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "SalaryStructures");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "SalaryPayments");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "SalaryComponents");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "ReturnOrders");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "RecurringInvoices");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Receipts");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "ReceiptCommands");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "PushSubscriptions");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Purchases");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "PurchaseOrders");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "ProductBatches");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "PayrollSettlements");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "PayrollPeriods");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "LeaveTypes");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "LeaveRequests");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "JournalLines");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "JournalEntries");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Invoices");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Holidays");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "GodownStocks");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Godowns");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "FinancialCommands");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Expenses");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Designations");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Departments");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "DeliveryPersons");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Clients");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "BusinessProfiles");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Branches");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "AttendanceRecords");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "AttendanceLocks");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "ApplicationSettings");

            migrationBuilder.DropColumn(
                name: "TenantKey",
                table: "Advances");
        }
    }
}
