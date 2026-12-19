using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HarishERP.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddDeliveryDriverFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "EmployeeId",
                table: "DeliveryPersons",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "VehicleNo",
                table: "DeliveryPersons",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "AssignedAt",
                table: "Deliveries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ClientPhone",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveredAt",
                table: "Deliveries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<double>(
                name: "DeliveryLat",
                table: "Deliveries",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<double>(
                name: "DeliveryLng",
                table: "Deliveries",
                type: "float",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FailureReason",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<int>(
                name: "OtpAttempts",
                table: "Deliveries",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "OtpExpiresAtUtc",
                table: "Deliveries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "OtpHash",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "OtpVerified",
                table: "Deliveries",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PaymentMode",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "PickedUpAt",
                table: "Deliveries",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ProofNote",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "ProofPhotoPath",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "RecipientName",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<string>(
                name: "SignaturePath",
                table: "Deliveries",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EmployeeId",
                table: "DeliveryPersons");

            migrationBuilder.DropColumn(
                name: "VehicleNo",
                table: "DeliveryPersons");

            migrationBuilder.DropColumn(
                name: "AssignedAt",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "ClientPhone",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "DeliveryLat",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "DeliveryLng",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "FailureReason",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "OtpAttempts",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "OtpExpiresAtUtc",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "OtpHash",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "OtpVerified",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "PaymentMode",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "PickedUpAt",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "ProofNote",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "ProofPhotoPath",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "RecipientName",
                table: "Deliveries");

            migrationBuilder.DropColumn(
                name: "SignaturePath",
                table: "Deliveries");
        }
    }
}
