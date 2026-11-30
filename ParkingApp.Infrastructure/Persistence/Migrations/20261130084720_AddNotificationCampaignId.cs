using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ParkingApp.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationCampaignId : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "CampaignId",
                table: "Notifications",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CampaignId_StaffId",
                table: "Notifications",
                columns: new[] { "CampaignId", "StaffId" });

            migrationBuilder.CreateIndex(
                name: "IX_Notifications_CampaignId_UserId",
                table: "Notifications",
                columns: new[] { "CampaignId", "UserId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Notifications_CampaignId_StaffId",
                table: "Notifications");

            migrationBuilder.DropIndex(
                name: "IX_Notifications_CampaignId_UserId",
                table: "Notifications");

            migrationBuilder.DropColumn(
                name: "CampaignId",
                table: "Notifications");
        }
    }
}
