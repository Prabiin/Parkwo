using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddBannersAndInsightMenus : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Banners",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LinkUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ImageFileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ImageUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    ImageContentType = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ImageSizeInBytes = table.Column<long>(type: "bigint", nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    StartsAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    EndsAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    DeletedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Banners", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("11154553-5ded-469a-bcb9-b8cfa8caf3fc"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "tag", "Promotions", null, "/promotions", 12, "Promotions", null, null },
                    { new Guid("5534962f-7844-4782-9a99-ff28787aacd8"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "history", "AuditLog", null, "/audit-log", 14, "Audit Log", null, null },
                    { new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "settings", "Settings", null, "/settings", 15, "Settings", null, null },
                    { new Guid("87b613b4-20c9-4d76-b134-94cf3b6eb3fa"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "calendar", "Bookings", null, "/bookings", 8, "Bookings", null, null },
                    { new Guid("cd69a848-e120-4145-97f5-82d2fb2735e7"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "flag", "Complaints", null, "/complaints", 13, "Complaints", null, null },
                    { new Guid("dd9d67da-3070-45c7-ab16-3624f27dd76b"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "image", "Banners", null, "/banners", 11, "Banners", null, null },
                    { new Guid("e17bd229-c70d-4523-b44d-abdd823ad505"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "star", "Reviews", null, "/reviews", 10, "Reviews", null, null },
                    { new Guid("f35c0f34-4fea-49fd-9373-e1127118e69d"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "receipt", "Transactions", null, null, 9, "Transactions", null, null }
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("09c66dca-48bd-46c7-a437-57b624d1b417"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Complaints", true, "Complaints", null, null },
                    { new Guid("25827daa-23b5-4ce3-9cc6-ef84c33d7cc2"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Booking", true, "Bookings", null, null },
                    { new Guid("30d52a2a-f0e2-4b84-b64d-9f44da9873c7"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Banner", true, "Banners", null, null },
                    { new Guid("42d5b775-45f1-4298-baa5-106570b510f1"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Add Banner", true, "Banners", null, null },
                    { new Guid("43dacf58-58ea-44e8-bd0b-e09f484478ab"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Bookings", true, "Bookings", null, null },
                    { new Guid("5178f923-5042-4e7a-a329-a6cb2ec73c2b"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Promotion", true, "Promotions", null, null },
                    { new Guid("5e945215-c024-45b3-ab71-cf943085e807"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Add Promotion", true, "Promotions", null, null },
                    { new Guid("63e993c1-a36a-4ad9-a083-502417a38f2a"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Settings", true, "Settings", null, null },
                    { new Guid("6f3f676b-af11-426d-a6ec-d5fe267d3dc5"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Review", true, "Reviews", null, null },
                    { new Guid("79cf45f4-97f7-4ce4-a97e-020bc299ad98"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Settings", true, "Settings", null, null },
                    { new Guid("9072d4c0-f8f5-43ac-b664-283914678b82"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Reviews", true, "Reviews", null, null },
                    { new Guid("938954cf-97e0-4fb4-851c-7360f3052b5f"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Complaint", true, "Complaints", null, null },
                    { new Guid("9ca84c14-b0f2-4cdc-a567-442a0aeba904"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Review", true, "Reviews", null, null },
                    { new Guid("a1e43e38-7f70-438c-ac38-9d00800d8900"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Banner", true, "Banners", null, null },
                    { new Guid("b53eab9d-d624-4879-8a6b-b61d6d981b87"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Promotion", true, "Promotions", null, null },
                    { new Guid("b8ea1b86-d2cc-4f7f-9128-a2330348b974"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Audit Log Entry", true, "AuditLog", null, null },
                    { new Guid("c57bce2d-299e-45bf-89e7-6c6773d669bc"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Promotion", true, "Promotions", null, null },
                    { new Guid("d9c9af75-5592-45c7-89b2-54f7d8bb3098"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Promotions", true, "Promotions", null, null },
                    { new Guid("dec9000e-4046-4c85-b58e-b54302020b8f"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Respond to and Resolve Complaints", true, "Complaints", null, null },
                    { new Guid("eb04c909-2481-41cf-95d7-55625e8e07c9"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Audit Log", true, "AuditLog", null, null },
                    { new Guid("ef3ed4b6-4588-411f-9314-b71803eb75d7"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Banner", true, "Banners", null, null },
                    { new Guid("fcf563b5-6815-4e71-acf7-0f70411ad0f5"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Banners", true, "Banners", null, null }
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("54c5667f-eca2-46fc-a2de-4a8c9248418b"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "timer", "OverstayPayments", new Guid("f35c0f34-4fea-49fd-9373-e1127118e69d"), "/transactions/overstay-payments", 2, "Overstay Payments", null, null },
                    { new Guid("991d76f7-0f2d-4438-ac77-76b04021551c"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "payments", "Payments", new Guid("f35c0f34-4fea-49fd-9373-e1127118e69d"), "/transactions/payments", 1, "Payments", null, null }
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("1660d356-3c59-4249-a6cf-270e478a34f7"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Payment", true, "Payments", null, null },
                    { new Guid("8e70e6ae-bb54-4351-893c-b23780c8ac2d"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Payments", true, "Payments", null, null },
                    { new Guid("c4c23816-1721-4a05-bc18-ccb0f9acdc20"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Overstay Payments", true, "OverstayPayments", null, null },
                    { new Guid("dfe5fe54-3140-4605-b454-6494e994af39"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Overstay Payment", true, "OverstayPayments", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Banners_IsActive_IsDeleted_SortOrder",
                table: "Banners",
                columns: new[] { "IsActive", "IsDeleted", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Banners");

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("09c66dca-48bd-46c7-a437-57b624d1b417"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("1660d356-3c59-4249-a6cf-270e478a34f7"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("25827daa-23b5-4ce3-9cc6-ef84c33d7cc2"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("30d52a2a-f0e2-4b84-b64d-9f44da9873c7"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("42d5b775-45f1-4298-baa5-106570b510f1"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("43dacf58-58ea-44e8-bd0b-e09f484478ab"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("5178f923-5042-4e7a-a329-a6cb2ec73c2b"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("5e945215-c024-45b3-ab71-cf943085e807"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("63e993c1-a36a-4ad9-a083-502417a38f2a"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("6f3f676b-af11-426d-a6ec-d5fe267d3dc5"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("79cf45f4-97f7-4ce4-a97e-020bc299ad98"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("8e70e6ae-bb54-4351-893c-b23780c8ac2d"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("9072d4c0-f8f5-43ac-b664-283914678b82"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("938954cf-97e0-4fb4-851c-7360f3052b5f"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("9ca84c14-b0f2-4cdc-a567-442a0aeba904"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("a1e43e38-7f70-438c-ac38-9d00800d8900"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("b53eab9d-d624-4879-8a6b-b61d6d981b87"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("b8ea1b86-d2cc-4f7f-9128-a2330348b974"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("c4c23816-1721-4a05-bc18-ccb0f9acdc20"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("c57bce2d-299e-45bf-89e7-6c6773d669bc"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("d9c9af75-5592-45c7-89b2-54f7d8bb3098"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("dec9000e-4046-4c85-b58e-b54302020b8f"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("dfe5fe54-3140-4605-b454-6494e994af39"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("eb04c909-2481-41cf-95d7-55625e8e07c9"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("ef3ed4b6-4588-411f-9314-b71803eb75d7"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("fcf563b5-6815-4e71-acf7-0f70411ad0f5"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("11154553-5ded-469a-bcb9-b8cfa8caf3fc"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("54c5667f-eca2-46fc-a2de-4a8c9248418b"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("5534962f-7844-4782-9a99-ff28787aacd8"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("87b613b4-20c9-4d76-b134-94cf3b6eb3fa"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("991d76f7-0f2d-4438-ac77-76b04021551c"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("cd69a848-e120-4145-97f5-82d2fb2735e7"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("dd9d67da-3070-45c7-ab16-3624f27dd76b"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("e17bd229-c70d-4523-b44d-abdd823ad505"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("f35c0f34-4fea-49fd-9373-e1127118e69d"));
        }
    }
}
