using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class RemoveParentMenuActions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("6eb12fd6-d082-43bf-e4a7-61c2539d0a97"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("7fc230e7-e193-44c0-f5b8-72d364ae1ba8"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("7fc291e6-d082-43bf-e4a7-61c2539d0ab8"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("80d341f8-f2a4-45d1-06c9-83e475bf2cb9"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("80d3a2f7-e193-44c0-f5b8-72d364ae1bc9"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("91e45209-03b5-46e2-17da-94f586c03dca"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("91e4b308-f2a4-45d1-06c9-83e475bf2cda"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("a2f5631a-14c6-47f3-28eb-a50697d14edb"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("a2f5c419-03b5-46e2-17da-94f586c03deb"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("b306d52a-14c6-47f3-28eb-a50697d14efc"));
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("6eb12fd6-d082-43bf-e4a7-61c2539d0a97"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Riders Management", true, "RidersManagement", null, null },
                    { new Guid("7fc230e7-e193-44c0-f5b8-72d364ae1ba8"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Riders Management", true, "RidersManagement", null, null },
                    { new Guid("7fc291e6-d082-43bf-e4a7-61c2539d0ab8"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Paid Parkings", true, "PaidParkings", null, null },
                    { new Guid("80d341f8-f2a4-45d1-06c9-83e475bf2cb9"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Add Riders Management", true, "RidersManagement", null, null },
                    { new Guid("80d3a2f7-e193-44c0-f5b8-72d364ae1bc9"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Paid Parkings", true, "PaidParkings", null, null },
                    { new Guid("91e45209-03b5-46e2-17da-94f586c03dca"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Riders Management", true, "RidersManagement", null, null },
                    { new Guid("91e4b308-f2a4-45d1-06c9-83e475bf2cda"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Add Paid Parking", true, "PaidParkings", null, null },
                    { new Guid("a2f5631a-14c6-47f3-28eb-a50697d14edb"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Riders Management", true, "RidersManagement", null, null },
                    { new Guid("a2f5c419-03b5-46e2-17da-94f586c03deb"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Paid Parking", true, "PaidParkings", null, null },
                    { new Guid("b306d52a-14c6-47f3-28eb-a50697d14efc"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Paid Parking", true, "PaidParkings", null, null }
                });
        }
    }
}
