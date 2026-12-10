using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddParkingChargeRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ParkingChargeRules",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FacilityId = table.Column<Guid>(type: "uuid", nullable: false),
                    VehicleType = table.Column<int>(type: "integer", nullable: false),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false),
                    ExtraEveryMinutes = table.Column<int>(type: "integer", nullable: true),
                    ExtraPriceNpr = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    CreatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<Guid>(type: "uuid", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParkingChargeRules", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParkingChargeRules_ParkingFacilities_FacilityId",
                        column: x => x.FacilityId,
                        principalTable: "ParkingFacilities",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ParkingChargeSlabs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RuleId = table.Column<Guid>(type: "uuid", nullable: false),
                    UpToMinutes = table.Column<int>(type: "integer", nullable: false),
                    PriceNpr = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ParkingChargeSlabs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ParkingChargeSlabs_ParkingChargeRules_RuleId",
                        column: x => x.RuleId,
                        principalTable: "ParkingChargeRules",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("3f6a1c52-8d47-4e1b-9a63-2c5e7b9d0f14"),
                column: "SortOrder",
                value: 3);

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("a4c7e2f9-1b36-4d58-8e0a-5f9b3c6d2e71"),
                column: "SortOrder",
                value: 4);

            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[] { new Guid("1d9b4e27-6a5c-4f83-b0e2-7c4a9d6f3e15"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "price", "ParkingChargeRules", new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"), "/settings/parking-charge-rules", 1, "Parking Charge Rules", null, null });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("2a7c5e91-3b48-4d06-9f1e-8c6b4a2d7e30"), "List", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "List Parking Charge Rules", true, "ParkingChargeRules", null, null },
                    { new Guid("3b8d6fa2-4c59-4e17-a02f-9d7c5b3e8f41"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View and Preview Parking Charge Rules", true, "ParkingChargeRules", null, null },
                    { new Guid("4c9e70b3-5d6a-4f28-b13a-ae8d6c4f9052"), "Add", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Add Parking Charge Rules", true, "ParkingChargeRules", null, null },
                    { new Guid("5daf81c4-6e7b-4039-824b-bf9e7d50a163"), "Edit", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Edit Parking Charge Rules", true, "ParkingChargeRules", null, null },
                    { new Guid("6eb092d5-7f8c-414a-935c-c0af8e61b274"), "Delete", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Delete Parking Charge Rules", true, "ParkingChargeRules", null, null }
                });

            migrationBuilder.CreateIndex(
                name: "IX_ParkingChargeRules_FacilityId_VehicleType",
                table: "ParkingChargeRules",
                columns: new[] { "FacilityId", "VehicleType" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ParkingChargeSlabs_RuleId_UpToMinutes",
                table: "ParkingChargeSlabs",
                columns: new[] { "RuleId", "UpToMinutes" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ParkingChargeSlabs");

            migrationBuilder.DropTable(
                name: "ParkingChargeRules");

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("2a7c5e91-3b48-4d06-9f1e-8c6b4a2d7e30"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("3b8d6fa2-4c59-4e17-a02f-9d7c5b3e8f41"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("4c9e70b3-5d6a-4f28-b13a-ae8d6c4f9052"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("5daf81c4-6e7b-4039-824b-bf9e7d50a163"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("6eb092d5-7f8c-414a-935c-c0af8e61b274"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("1d9b4e27-6a5c-4f83-b0e2-7c4a9d6f3e15"));

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("3f6a1c52-8d47-4e1b-9a63-2c5e7b9d0f14"),
                column: "SortOrder",
                value: 1);

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("a4c7e2f9-1b36-4d58-8e0a-5f9b3c6d2e71"),
                column: "SortOrder",
                value: 3);
        }
    }
}
