using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedSmsOtpBackOfficeMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[] { new Guid("7a1c2d3e-4f50-4b61-8c72-93d4e5f60718"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "sms", "SmsOtp", null, "/sms-otp", 17, "SMS / OTP", null, null });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("8b2d3e4f-5061-4c72-9d83-a4e5f6071829"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Check SMS status, balance and delivery reports", true, "SmsOtp", null, null },
                    { new Guid("9c3e4f50-6172-4d83-ae94-b5f607182930"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Send test SMS from BackOffice", true, "SmsOtp", null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("8b2d3e4f-5061-4c72-9d83-a4e5f6071829"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("9c3e4f50-6172-4d83-ae94-b5f607182930"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("7a1c2d3e-4f50-4b61-8c72-93d4e5f60718"));
        }
    }
}
