using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReviewRulesPayoutAccountAndBirthdayGreeting : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "LastBirthdayGreetingYear",
                table: "Users",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutAccountName",
                table: "ParkingProviders",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutAccountNumber",
                table: "ParkingProviders",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PayoutAccountUpdatedAtUtc",
                table: "ParkingProviders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "PayoutAccountVerifiedAtUtc",
                table: "ParkingProviders",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutBankName",
                table: "ParkingProviders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PayoutBranchName",
                table: "ParkingProviders",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastBirthdayGreetingYear",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PayoutAccountName",
                table: "ParkingProviders");

            migrationBuilder.DropColumn(
                name: "PayoutAccountNumber",
                table: "ParkingProviders");

            migrationBuilder.DropColumn(
                name: "PayoutAccountUpdatedAtUtc",
                table: "ParkingProviders");

            migrationBuilder.DropColumn(
                name: "PayoutAccountVerifiedAtUtc",
                table: "ParkingProviders");

            migrationBuilder.DropColumn(
                name: "PayoutBankName",
                table: "ParkingProviders");

            migrationBuilder.DropColumn(
                name: "PayoutBranchName",
                table: "ParkingProviders");
        }
    }
}
