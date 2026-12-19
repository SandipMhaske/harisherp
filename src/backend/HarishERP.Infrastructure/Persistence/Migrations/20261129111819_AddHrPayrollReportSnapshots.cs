using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddHrPayrollReportSnapshots : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "SalaryPayments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Method",
                table: "SalaryPayments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "NetPayable",
                table: "SalaryPayments",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "SalaryPayments",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Department",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "Designation",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "EmployeeName",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "Payslips",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "PaidDays",
                table: "Payslips",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "UnpaidDays",
                table: "Payslips",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "PayrollRuns",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "TotalDeductions",
                table: "PayrollRuns",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalGrossEarnings",
                table: "PayrollRuns",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "TotalNetPay",
                table: "PayrollRuns",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Accrued",
                table: "LeaveBalances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Adjusted",
                table: "LeaveBalances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "CarryForward",
                table: "LeaveBalances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "LeaveBalances",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<decimal>(
                name: "OpeningBalance",
                table: "LeaveBalances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "Used",
                table: "LeaveBalances",
                type: "decimal(18,4)",
                precision: 18,
                scale: 4,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "EmploymentType",
                table: "Employees",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "LegacyId",
                table: "Employees",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ReportingManager",
                table: "Employees",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            // Backfill existing rows so old payments keep their meaning (shortcut: no legacy status was stored on this schema).
            // Dynamic SQL lets the idempotent deploy script resolve [Status] after the ALTER TABLE statements in the same batch.
            migrationBuilder.Sql("""EXEC(N'UPDATE [SalaryPayments] SET [Status] = ''pending'', [Method] = [Mode], [NetPayable] = [Amount] WHERE [Status] = N'''';');""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "SalaryPayments");

            migrationBuilder.DropColumn(
                name: "Method",
                table: "SalaryPayments");

            migrationBuilder.DropColumn(
                name: "NetPayable",
                table: "SalaryPayments");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "SalaryPayments");

            migrationBuilder.DropColumn(
                name: "Department",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "Designation",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "EmployeeName",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "PaidDays",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "UnpaidDays",
                table: "Payslips");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "TotalDeductions",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "TotalGrossEarnings",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "TotalNetPay",
                table: "PayrollRuns");

            migrationBuilder.DropColumn(
                name: "Accrued",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "Adjusted",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "CarryForward",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "OpeningBalance",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "Used",
                table: "LeaveBalances");

            migrationBuilder.DropColumn(
                name: "EmploymentType",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "LegacyId",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "ReportingManager",
                table: "Employees");
        }
    }
}
