using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddSettingsAndJobRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "JobRuns",
                columns: table => new
                {
                    JobKey = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Schedule = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ExpectedEverySeconds = table.Column<int>(type: "integer", nullable: false),
                    IsEnabled = table.Column<bool>(type: "boolean", nullable: false),
                    LastStartedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastFinishedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastSucceededAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    LastOutcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    LastSummary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    LastError = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    LastDurationMs = table.Column<long>(type: "bigint", nullable: true),
                    NextRunAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_JobRuns", x => x.JobKey);
                });

            migrationBuilder.CreateTable(
                name: "SystemSettings",
                columns: table => new
                {
                    Key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Value = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    UpdatedAtUtc = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SystemSettings", x => x.Key);
                });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("63e993c1-a36a-4ad9-a083-502417a38f2a"),
                columns: new[] { "DisplayName", "MenuKey" },
                values: new object[] { "View Default Values", "DefaultValues" });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("79cf45f4-97f7-4ce4-a97e-020bc299ad98"),
                columns: new[] { "DisplayName", "MenuKey" },
                values: new object[] { "Change and Reset Default Values", "DefaultValues" });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"),
                column: "Route",
                value: null);

            migrationBuilder.InsertData(
                table: "BackOfficeMenus",
                columns: new[] { "Id", "CreatedAtUtc", "CreatedBy", "Icon", "Key", "ParentMenuId", "Route", "SortOrder", "Title", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("3f6a1c52-8d47-4e1b-9a63-2c5e7b9d0f14"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "tune", "DefaultValues", new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"), "/settings/default-values", 1, "Default Values", null, null },
                    { new Guid("6b2e9d71-4c08-4f35-b1a7-8e3d5f2c6a90"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "calculate", "RateCalculator", new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"), "/settings/rate-calculator", 2, "Rate Calculator", null, null },
                    { new Guid("a4c7e2f9-1b36-4d58-8e0a-5f9b3c6d2e71"), new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "schedule", "JobStatus", new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"), "/settings/jobs", 3, "Job Status", null, null }
                });

            migrationBuilder.InsertData(
                table: "BackOfficeMenuActions",
                columns: new[] { "Id", "ActionKey", "CreatedAtUtc", "CreatedBy", "DisplayName", "IsActive", "MenuKey", "UpdatedAtUtc", "UpdatedBy" },
                values: new object[,]
                {
                    { new Guid("c2d8f4a6-7e19-4b53-9f0c-1a6e8d3b5c27"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "Use Rate Calculator", true, "RateCalculator", null, null },
                    { new Guid("e5f3b7c1-9a24-4d76-b8e5-3c1a7f6d9b02"), "View", new DateTimeOffset(new DateTime(1970, 1, 1, 0, 0, 0, 0, DateTimeKind.Unspecified), new TimeSpan(0, 0, 0, 0, 0)), null, "View Background Job Status", true, "JobStatus", null, null }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "JobRuns");

            migrationBuilder.DropTable(
                name: "SystemSettings");

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("c2d8f4a6-7e19-4b53-9f0c-1a6e8d3b5c27"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("e5f3b7c1-9a24-4d76-b8e5-3c1a7f6d9b02"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("3f6a1c52-8d47-4e1b-9a63-2c5e7b9d0f14"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("6b2e9d71-4c08-4f35-b1a7-8e3d5f2c6a90"));

            migrationBuilder.DeleteData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("a4c7e2f9-1b36-4d58-8e0a-5f9b3c6d2e71"));

            migrationBuilder.UpdateData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("63e993c1-a36a-4ad9-a083-502417a38f2a"),
                columns: new[] { "DisplayName", "MenuKey" },
                values: new object[] { "View Settings", "Settings" });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenuActions",
                keyColumn: "Id",
                keyValue: new Guid("79cf45f4-97f7-4ce4-a97e-020bc299ad98"),
                columns: new[] { "DisplayName", "MenuKey" },
                values: new object[] { "Edit Settings", "Settings" });

            migrationBuilder.UpdateData(
                table: "BackOfficeMenus",
                keyColumn: "Id",
                keyValue: new Guid("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a"),
                column: "Route",
                value: "/settings");
        }
    }
}
