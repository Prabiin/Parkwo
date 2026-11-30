using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class SeedNotificationsBackOfficeMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[] { new Guid("b6f9e0d5-6c11-4b9f-9f2d-2e8a1c7b5a36"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "notification", "Notifications", null, "/notifications", 16, "Notifications", null, null });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("c8a4e1d2-5f0b-4c37-9b6e-3d1a7f2c8e94"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Notification Campaigns", true, "Notifications", null, null },
                    { new Guid("d9b5f2e3-60ac-4d48-8c7f-4e2b809d3fa5"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Notification Campaign", true, "Notifications", null, null },
                    { new Guid("ea6c03f4-71bd-4e59-9d80-5f3c91a4e0b6"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Create and Send Notification Campaigns", true, "Notifications", null, null },
                    { new Guid("fb7d1405-82ce-4f60-8e91-604da2b5f1c7"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Cancel Notification Campaigns", true, "Notifications", null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("c8a4e1d2-5f0b-4c37-9b6e-3d1a7f2c8e94"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("d9b5f2e3-60ac-4d48-8c7f-4e2b809d3fa5"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("ea6c03f4-71bd-4e59-9d80-5f3c91a4e0b6"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("fb7d1405-82ce-4f60-8e91-604da2b5f1c7"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("b6f9e0d5-6c11-4b9f-9f2d-2e8a1c7b5a36"));
        }
    }
}
