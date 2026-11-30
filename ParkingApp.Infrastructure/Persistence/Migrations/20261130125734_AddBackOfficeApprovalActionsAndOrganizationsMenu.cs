using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBackOfficeApprovalActionsAndOrganizationsMenu : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("ad4f5061-7283-4e94-bfa5-c60718293a41"), "Approve", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Approve parking facility or capacity requests", true, "Facilities", null, null },
                    { new Guid("be506172-8394-4fa5-0b6d-718293a4b52c"), "Decline", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Decline parking facility or capacity requests", true, "Facilities", null, null },
                    { new Guid("cf617283-94a5-40b6-1c7e-8293a4b5c63d"), "Approve", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Approve driving licenses", true, "Licenses", null, null },
                    { new Guid("d0728394-a5b6-41c7-2d8f-93a4b5c6d74e"), "Decline", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Decline driving licenses", true, "Licenses", null, null },
                    { new Guid("e18394a5-b6c7-42d8-3e90-a4b5c6d7e85f"), "Approve", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Approve withdrawal requests", true, "Withdrawals", null, null },
                    { new Guid("f294a5b6-c7d8-43e9-4f01-b5c6d7e8f960"), "Decline", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Decline withdrawal requests", true, "Withdrawals", null, null }
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[] { new Guid("8b2d3e4f-5061-4d72-8e93-a4f5b6071829"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "organization", "Organizations", null, "/organizations", 18, "Organizations", null, null });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("03a5b6c7-d8e9-440a-5012-c6d7e8f90171"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List organizations", true, "Organizations", null, null },
                    { new Guid("14b6c7d8-e9f0-451b-6123-d7e8f901a282"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View organization details", true, "Organizations", null, null },
                    { new Guid("25c7d8e9-f001-462c-7234-e8f901a2b393"), "Approve", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Approve organizations", true, "Organizations", null, null },
                    { new Guid("36d8e9f0-0112-473d-8345-f901a2b3c4a4"), "Decline", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Decline organizations", true, "Organizations", null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("03a5b6c7-d8e9-440a-5012-c6d7e8f90171"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("14b6c7d8-e9f0-451b-6123-d7e8f901a282"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("25c7d8e9-f001-462c-7234-e8f901a2b393"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("36d8e9f0-0112-473d-8345-f901a2b3c4a4"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("ad4f5061-7283-4e94-bfa5-c60718293a41"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("be506172-8394-4fa5-0b6d-718293a4b52c"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("cf617283-94a5-40b6-1c7e-8293a4b5c63d"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("d0728394-a5b6-41c7-2d8f-93a4b5c6d74e"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("e18394a5-b6c7-42d8-3e90-a4b5c6d7e85f"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("f294a5b6-c7d8-43e9-4f01-b5c6d7e8f960"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("8b2d3e4f-5061-4d72-8e93-a4f5b6071829"));
        }
    }
}
