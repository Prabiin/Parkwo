using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkingApp.Domain.BackOffice.Menu;

namespace ParkingApp.Infrastructure.Persistence.Configurations;

public class BackOfficeMenuActionConfiguration : IEntityTypeConfiguration<BackOfficeMenuAction>
{
    // Random GUIDs for seed data
    private static readonly Guid ActionDashboardViewId = new("e5f9a7b6-6f8b-4d9c-5e6a-3f8c7d9e0a1b");
    private static readonly Guid ActionRoleListId = new("f6a8b7c5-5e9c-4a8d-4f7b-2e9d8c7f6a1c");
    private static readonly Guid ActionRoleAddId = new("a7b9c8d6-4d8e-4f7a-3e8c-1d8f7c6b5a9d");
    private static readonly Guid ActionRoleEditId = new("b8c9d7e5-3c7f-4e8b-2d9a-0c9e8d7f6b4c");
    private static readonly Guid ActionRoleDeleteId = new("c9d8e7f4-2b6e-4d9c-1c8b-9f8e7d6c5b3a");
    private static readonly Guid ActionRoleViewId = new("d8e7f6a3-1a5d-4c8e-0b9c-8e7f6d5c4b2f");
    private static readonly Guid ActionUserListId = new("e7f6a5b2-0f4c-4b9d-9a8f-7e6d5c4b3a1e");
    private static readonly Guid ActionUserAddId = new("f6a5b4c1-9e3b-4a8c-8f7e-6d5c4b3a2f0d");
    private static readonly Guid ActionUserEditId = new("a5b4c3d2-8d2a-4f7b-7e6d-5c4b3a2f1e9c");
    private static readonly Guid ActionUserDeleteId = new("b4c3d2e1-7c1f-4e8a-6d5c-4b3a2f1e0d8b");
    private static readonly Guid ActionUserViewId = new("c3d2e1f0-6b0e-4d9f-5c4b-3a2f1e0d9c7a");

    // Actions added after the initial RBAC rollout. One set of the five plain
    // actions (List, View, Add, Edit, Delete) per new menu. Uniqueness is on
    // (MenuKey, ActionKey), so the same ActionKey under a different MenuKey is
    // a different row and never collides.
    private static readonly Guid ActionStaffListId = new("2a7f4c91-8b3d-4e6a-9f52-1c7d0e4b8a63");
    private static readonly Guid ActionStaffViewId = new("3b8e5da2-9c4e-4f7b-a063-2d8e1f5c9b74");
    private static readonly Guid ActionStaffAddId = new("4c9f6eb3-ad5f-408c-b174-3e9f206ad85c");
    private static readonly Guid ActionStaffEditId = new("5da07fc4-be60-419d-c285-4fa0317be96d");
    private static readonly Guid ActionStaffDeleteId = new("6eb180d5-cf71-42ae-d396-50b1428cf9a7");

    private static readonly Guid ActionPaidParkingsListId = new("7fc291e6-d082-43bf-e4a7-61c2539d0ab8");
    private static readonly Guid ActionPaidParkingsViewId = new("80d3a2f7-e193-44c0-f5b8-72d364ae1bc9");
    private static readonly Guid ActionPaidParkingsAddId = new("91e4b308-f2a4-45d1-06c9-83e475bf2cda");
    private static readonly Guid ActionPaidParkingsEditId = new("a2f5c419-03b5-46e2-17da-94f586c03deb");
    private static readonly Guid ActionPaidParkingsDeleteId = new("b306d52a-14c6-47f3-28eb-a50697d14efc");

    private static readonly Guid ActionFacilitiesListId = new("c417e63b-25d7-4804-39fc-b617a8e25f0d");
    private static readonly Guid ActionFacilitiesViewId = new("d528f74c-36e8-4915-4a0d-c728b9f3601e");
    private static readonly Guid ActionFacilitiesAddId = new("e639a85d-47f9-4a26-5b1e-d839ca04712f");
    private static readonly Guid ActionFacilitiesEditId = new("f74ab96e-580a-4b37-6c2f-e94adb158230");
    private static readonly Guid ActionFacilitiesDeleteId = new("085bca7f-691b-4c48-7d30-fa5bec269341");

    private static readonly Guid ActionProvidersListId = new("196cdb80-7a2c-4d59-8e41-0b6cfd37a452");
    private static readonly Guid ActionProvidersViewId = new("2a7dec91-8b3d-4e6a-9f52-1c7d0e48b563");
    private static readonly Guid ActionProvidersAddId = new("3b8efda2-9c4e-4f7b-a063-2d8e1f59c674");
    private static readonly Guid ActionProvidersEditId = new("4c9f0eb3-ad5f-408c-b174-3e9f206ad785");
    private static readonly Guid ActionProvidersDeleteId = new("5da01fc4-be60-419d-c285-4fa0317be896");

    private static readonly Guid ActionRidersManagementListId = new("6eb12fd6-d082-43bf-e4a7-61c2539d0a97");
    private static readonly Guid ActionRidersManagementViewId = new("7fc230e7-e193-44c0-f5b8-72d364ae1ba8");
    private static readonly Guid ActionRidersManagementAddId = new("80d341f8-f2a4-45d1-06c9-83e475bf2cb9");
    private static readonly Guid ActionRidersManagementEditId = new("91e45209-03b5-46e2-17da-94f586c03dca");
    private static readonly Guid ActionRidersManagementDeleteId = new("a2f5631a-14c6-47f3-28eb-a50697d14edb");

    private static readonly Guid ActionLicensesListId = new("b306742b-25d7-4804-39fc-b617a8e25f0c");
    private static readonly Guid ActionLicensesViewId = new("c417853c-36e8-4915-4a0d-c728b9f3601d");
    private static readonly Guid ActionLicensesAddId = new("d528964d-47f9-4a26-5b1e-d839ca04712e");
    private static readonly Guid ActionLicensesEditId = new("e639a75e-580a-4b37-6c2f-e94adb15823f");
    private static readonly Guid ActionLicensesDeleteId = new("f74ab86f-691b-4c48-7d30-fa5bec269340");

    private static readonly Guid ActionRidersListId = new("085bc970-7a2c-4d59-8e41-0b6cfd37a451");
    private static readonly Guid ActionRidersViewId = new("196cda81-8b3d-4e6a-9f52-1c7d0e48b562");
    private static readonly Guid ActionRidersAddId = new("2a7deb92-9c4e-4f7b-a063-2d8e1f59c673");
    private static readonly Guid ActionRidersEditId = new("3b8efca3-ad5f-408c-b174-3e9f206ad784");
    private static readonly Guid ActionRidersDeleteId = new("4c9f0db4-be60-419d-c285-4fa0317be895");

    private static readonly Guid ActionFreeParkingsListId = new("5da01ec5-cf71-42ae-d396-50b1428cf9a6");
    private static readonly Guid ActionFreeParkingsViewId = new("a2f5631b-25d7-4804-39fc-b617a8e25f0b");
    private static readonly Guid ActionFreeParkingsAddId = new("b306742c-36e8-4915-4a0d-c728b9f3601c");
    private static readonly Guid ActionFreeParkingsEditId = new("c417853d-47f9-4a26-5b1e-d839ca04712d");
    private static readonly Guid ActionFreeParkingsDeleteId = new("d528964e-580a-4b37-6c2f-e94adb15823e");

    // Withdrawals: List the queue, View one, Edit = approve / reject / mark paid / mark failed.
    private static readonly Guid ActionWithdrawalsListId = new("d10f46f1-2710-484d-a01d-7ee225c1da6a");
    private static readonly Guid ActionWithdrawalsViewId = new("985d26f7-3429-4044-9f23-8c2247dc5ffa");
    private static readonly Guid ActionWithdrawalsEditId = new("b90e1adb-f38a-4302-9206-caff14fc11a4");

    // Insight, content and operations menus. Promotions, Complaints and
    // Settings are placeholders until their pages are built.
    private static readonly Guid ActionBookingsListId = new("43dacf58-58ea-44e8-bd0b-e09f484478ab");
    private static readonly Guid ActionBookingsViewId = new("25827daa-23b5-4ce3-9cc6-ef84c33d7cc2");
    private static readonly Guid ActionPaymentsListId = new("8e70e6ae-bb54-4351-893c-b23780c8ac2d");
    private static readonly Guid ActionPaymentsViewId = new("1660d356-3c59-4249-a6cf-270e478a34f7");
    private static readonly Guid ActionOverstayPaymentsListId = new("c4c23816-1721-4a05-bc18-ccb0f9acdc20");
    private static readonly Guid ActionOverstayPaymentsViewId = new("dfe5fe54-3140-4605-b454-6494e994af39");
    private static readonly Guid ActionReviewsListId = new("9072d4c0-f8f5-43ac-b664-283914678b82");
    private static readonly Guid ActionReviewsViewId = new("9ca84c14-b0f2-4cdc-a567-442a0aeba904");
    private static readonly Guid ActionReviewsDeleteId = new("6f3f676b-af11-426d-a6ec-d5fe267d3dc5");
    private static readonly Guid ActionBannersListId = new("fcf563b5-6815-4e71-acf7-0f70411ad0f5");
    private static readonly Guid ActionBannersViewId = new("a1e43e38-7f70-438c-ac38-9d00800d8900");
    private static readonly Guid ActionBannersAddId = new("42d5b775-45f1-4298-baa5-106570b510f1");
    private static readonly Guid ActionBannersEditId = new("30d52a2a-f0e2-4b84-b64d-9f44da9873c7");
    private static readonly Guid ActionBannersDeleteId = new("ef3ed4b6-4588-411f-9314-b71803eb75d7");
    private static readonly Guid ActionPromotionsListId = new("d9c9af75-5592-45c7-89b2-54f7d8bb3098");
    private static readonly Guid ActionPromotionsViewId = new("5178f923-5042-4e7a-a329-a6cb2ec73c2b");
    private static readonly Guid ActionPromotionsAddId = new("5e945215-c024-45b3-ab71-cf943085e807");
    private static readonly Guid ActionPromotionsEditId = new("b53eab9d-d624-4879-8a6b-b61d6d981b87");
    private static readonly Guid ActionPromotionsDeleteId = new("c57bce2d-299e-45bf-89e7-6c6773d669bc");
    private static readonly Guid ActionComplaintsListId = new("09c66dca-48bd-46c7-a437-57b624d1b417");
    private static readonly Guid ActionComplaintsViewId = new("938954cf-97e0-4fb4-851c-7360f3052b5f");
    private static readonly Guid ActionComplaintsEditId = new("dec9000e-4046-4c85-b58e-b54302020b8f");
    private static readonly Guid ActionAuditLogListId = new("eb04c909-2481-41cf-95d7-55625e8e07c9");
    private static readonly Guid ActionAuditLogViewId = new("b8ea1b86-d2cc-4f7f-9128-a2330348b974");
    private static readonly Guid ActionSettingsViewId = new("63e993c1-a36a-4ad9-a083-502417a38f2a");
    private static readonly Guid ActionSettingsEditId = new("79cf45f4-97f7-4ce4-a97e-020bc299ad98");

    // BackOffice notification campaigns (broadcast, including promotions).
    private static readonly Guid ActionNotificationsListId = new("c8a4e1d2-5f0b-4c37-9b6e-3d1a7f2c8e94");
    private static readonly Guid ActionNotificationsViewId = new("d9b5f2e3-60ac-4d48-8c7f-4e2b809d3fa5");
    private static readonly Guid ActionNotificationsAddId = new("ea6c03f4-71bd-4e59-9d80-5f3c91a4e0b6");
    private static readonly Guid ActionNotificationsEditId = new("fb7d1405-82ce-4f60-8e91-604da2b5f1c7");

    private static readonly Guid ActionSmsOtpViewId = new("8b2d3e4f-5061-4c72-9d83-a4e5f6071829");
    private static readonly Guid ActionSmsOtpAddId = new("9c3e4f50-6172-4d83-ae94-b5f607182930");

    private static readonly Guid ActionFacilitiesApproveId = new("ad4f5061-7283-4e94-bfa5-c60718293a41");
    private static readonly Guid ActionFacilitiesDeclineId = new("be506172-8394-4fa5-0b6d-718293a4b52c");
    private static readonly Guid ActionLicensesApproveId = new("cf617283-94a5-40b6-1c7e-8293a4b5c63d");
    private static readonly Guid ActionLicensesDeclineId = new("d0728394-a5b6-41c7-2d8f-93a4b5c6d74e");
    private static readonly Guid ActionWithdrawalsApproveId = new("e18394a5-b6c7-42d8-3e90-a4b5c6d7e85f");
    private static readonly Guid ActionWithdrawalsDeclineId = new("f294a5b6-c7d8-43e9-4f01-b5c6d7e8f960");
    private static readonly Guid ActionOrganizationsListId = new("03a5b6c7-d8e9-440a-5012-c6d7e8f90171");
    private static readonly Guid ActionOrganizationsViewId = new("14b6c7d8-e9f0-451b-6123-d7e8f901a282");
    private static readonly Guid ActionOrganizationsApproveId = new("25c7d8e9-f001-462c-7234-e8f901a2b393");
    private static readonly Guid ActionOrganizationsDeclineId = new("36d8e9f0-0112-473d-8345-f901a2b3c4a4");

    private static readonly DateTimeOffset SeedTime = new(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<BackOfficeMenuAction> builder)
    {
        builder.ToTable("BackOfficeMenuActions");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.MenuKey)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.ActionKey)
            .IsRequired()
            .HasMaxLength(50);

        builder.Property(x => x.DisplayName)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.IsActive)
            .IsRequired()
            .HasDefaultValue(true);

        builder.HasIndex(x => new { x.MenuKey, x.ActionKey })
            .IsUnique();

        builder.HasOne(x => x.Menu)
            .WithMany(x => x.Actions)
            .HasForeignKey(x => x.MenuKey)
            .HasPrincipalKey(x => x.Key)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(x => x.RoleMenuActions)
            .WithOne(x => x.MenuAction)
            .HasForeignKey(x => x.MenuActionId)
            .OnDelete(DeleteBehavior.Cascade);

        // Seed data
        builder.HasData(
            new BackOfficeMenuAction
            {
                Id = ActionDashboardViewId,
                MenuKey = "Dashboard",
                ActionKey = "View",
                DisplayName = "View Dashboard",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRoleListId,
                MenuKey = "Role",
                ActionKey = "List",
                DisplayName = "List Roles",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRoleAddId,
                MenuKey = "Role",
                ActionKey = "Add",
                DisplayName = "Add Role",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRoleEditId,
                MenuKey = "Role",
                ActionKey = "Edit",
                DisplayName = "Edit Role",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRoleDeleteId,
                MenuKey = "Role",
                ActionKey = "Delete",
                DisplayName = "Delete Role",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRoleViewId,
                MenuKey = "Role",
                ActionKey = "View",
                DisplayName = "View Role Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionUserListId,
                MenuKey = "User",
                ActionKey = "List",
                DisplayName = "List Users",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionUserAddId,
                MenuKey = "User",
                ActionKey = "Add",
                DisplayName = "Add User",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionUserEditId,
                MenuKey = "User",
                ActionKey = "Edit",
                DisplayName = "Edit User",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionUserDeleteId,
                MenuKey = "User",
                ActionKey = "Delete",
                DisplayName = "Delete User",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionUserViewId,
                MenuKey = "User",
                ActionKey = "View",
                DisplayName = "View User Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionStaffListId,
                MenuKey = "StaffManagement",
                ActionKey = "List",
                DisplayName = "List Staff",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionStaffViewId,
                MenuKey = "StaffManagement",
                ActionKey = "View",
                DisplayName = "View Staff Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionStaffAddId,
                MenuKey = "StaffManagement",
                ActionKey = "Add",
                DisplayName = "Add Staff",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionStaffEditId,
                MenuKey = "StaffManagement",
                ActionKey = "Edit",
                DisplayName = "Edit Staff",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionStaffDeleteId,
                MenuKey = "StaffManagement",
                ActionKey = "Delete",
                DisplayName = "Delete Staff",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionPaidParkingsListId,
                MenuKey = "PaidParkings",
                ActionKey = "List",
                DisplayName = "List Paid Parkings",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionPaidParkingsViewId,
                MenuKey = "PaidParkings",
                ActionKey = "View",
                DisplayName = "View Paid Parkings",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionPaidParkingsAddId,
                MenuKey = "PaidParkings",
                ActionKey = "Add",
                DisplayName = "Add Paid Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionPaidParkingsEditId,
                MenuKey = "PaidParkings",
                ActionKey = "Edit",
                DisplayName = "Edit Paid Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionPaidParkingsDeleteId,
                MenuKey = "PaidParkings",
                ActionKey = "Delete",
                DisplayName = "Delete Paid Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFacilitiesListId,
                MenuKey = "Facilities",
                ActionKey = "List",
                DisplayName = "List Parking Facilities",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFacilitiesViewId,
                MenuKey = "Facilities",
                ActionKey = "View",
                DisplayName = "View Parking Facility Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFacilitiesAddId,
                MenuKey = "Facilities",
                ActionKey = "Add",
                DisplayName = "Add Parking Facility",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFacilitiesEditId,
                MenuKey = "Facilities",
                ActionKey = "Edit",
                DisplayName = "Edit Parking Facility",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFacilitiesDeleteId,
                MenuKey = "Facilities",
                ActionKey = "Delete",
                DisplayName = "Delete Parking Facility",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionProvidersListId,
                MenuKey = "Providers",
                ActionKey = "List",
                DisplayName = "List Parking Providers",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionProvidersViewId,
                MenuKey = "Providers",
                ActionKey = "View",
                DisplayName = "View Parking Provider Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionProvidersAddId,
                MenuKey = "Providers",
                ActionKey = "Add",
                DisplayName = "Add Parking Provider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionProvidersEditId,
                MenuKey = "Providers",
                ActionKey = "Edit",
                DisplayName = "Edit Parking Provider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionProvidersDeleteId,
                MenuKey = "Providers",
                ActionKey = "Delete",
                DisplayName = "Delete Parking Provider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersManagementListId,
                MenuKey = "RidersManagement",
                ActionKey = "List",
                DisplayName = "List Riders Management",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersManagementViewId,
                MenuKey = "RidersManagement",
                ActionKey = "View",
                DisplayName = "View Riders Management",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersManagementAddId,
                MenuKey = "RidersManagement",
                ActionKey = "Add",
                DisplayName = "Add Riders Management",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersManagementEditId,
                MenuKey = "RidersManagement",
                ActionKey = "Edit",
                DisplayName = "Edit Riders Management",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersManagementDeleteId,
                MenuKey = "RidersManagement",
                ActionKey = "Delete",
                DisplayName = "Delete Riders Management",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionLicensesListId,
                MenuKey = "Licenses",
                ActionKey = "List",
                DisplayName = "List Licenses",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionLicensesViewId,
                MenuKey = "Licenses",
                ActionKey = "View",
                DisplayName = "View License Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionLicensesAddId,
                MenuKey = "Licenses",
                ActionKey = "Add",
                DisplayName = "Add License",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionLicensesEditId,
                MenuKey = "Licenses",
                ActionKey = "Edit",
                DisplayName = "Edit License",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionLicensesDeleteId,
                MenuKey = "Licenses",
                ActionKey = "Delete",
                DisplayName = "Delete License",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersListId,
                MenuKey = "Riders",
                ActionKey = "List",
                DisplayName = "List Riders",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersViewId,
                MenuKey = "Riders",
                ActionKey = "View",
                DisplayName = "View Rider Details",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersAddId,
                MenuKey = "Riders",
                ActionKey = "Add",
                DisplayName = "Add Rider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersEditId,
                MenuKey = "Riders",
                ActionKey = "Edit",
                DisplayName = "Edit Rider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionRidersDeleteId,
                MenuKey = "Riders",
                ActionKey = "Delete",
                DisplayName = "Delete Rider",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFreeParkingsListId,
                MenuKey = "FreeParkings",
                ActionKey = "List",
                DisplayName = "List Free Parkings",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFreeParkingsViewId,
                MenuKey = "FreeParkings",
                ActionKey = "View",
                DisplayName = "View Free Parkings",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFreeParkingsAddId,
                MenuKey = "FreeParkings",
                ActionKey = "Add",
                DisplayName = "Add Free Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFreeParkingsEditId,
                MenuKey = "FreeParkings",
                ActionKey = "Edit",
                DisplayName = "Edit Free Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionFreeParkingsDeleteId,
                MenuKey = "FreeParkings",
                ActionKey = "Delete",
                DisplayName = "Delete Free Parking",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionWithdrawalsListId,
                MenuKey = "Withdrawals",
                ActionKey = "List",
                DisplayName = "List Withdrawal Requests",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionWithdrawalsViewId,
                MenuKey = "Withdrawals",
                ActionKey = "View",
                DisplayName = "View Withdrawal Request",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenuAction
            {
                Id = ActionWithdrawalsEditId,
                MenuKey = "Withdrawals",
                ActionKey = "Edit",
                DisplayName = "Approve, Reject and Settle Withdrawals",
                IsActive = true,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            Seed(ActionBookingsListId, "Bookings", "List", "List Bookings"),
            Seed(ActionBookingsViewId, "Bookings", "View", "View Booking"),
            Seed(ActionPaymentsListId, "Payments", "List", "List Payments"),
            Seed(ActionPaymentsViewId, "Payments", "View", "View Payment"),
            Seed(ActionOverstayPaymentsListId, "OverstayPayments", "List", "List Overstay Payments"),
            Seed(ActionOverstayPaymentsViewId, "OverstayPayments", "View", "View Overstay Payment"),
            Seed(ActionReviewsListId, "Reviews", "List", "List Reviews"),
            Seed(ActionReviewsViewId, "Reviews", "View", "View Review"),
            Seed(ActionReviewsDeleteId, "Reviews", "Delete", "Delete Review"),
            Seed(ActionBannersListId, "Banners", "List", "List Banners"),
            Seed(ActionBannersViewId, "Banners", "View", "View Banner"),
            Seed(ActionBannersAddId, "Banners", "Add", "Add Banner"),
            Seed(ActionBannersEditId, "Banners", "Edit", "Edit Banner"),
            Seed(ActionBannersDeleteId, "Banners", "Delete", "Delete Banner"),
            Seed(ActionPromotionsListId, "Promotions", "List", "List Promotions"),
            Seed(ActionPromotionsViewId, "Promotions", "View", "View Promotion"),
            Seed(ActionPromotionsAddId, "Promotions", "Add", "Add Promotion"),
            Seed(ActionPromotionsEditId, "Promotions", "Edit", "Edit Promotion"),
            Seed(ActionPromotionsDeleteId, "Promotions", "Delete", "Delete Promotion"),
            Seed(ActionComplaintsListId, "Complaints", "List", "List Complaints"),
            Seed(ActionComplaintsViewId, "Complaints", "View", "View Complaint"),
            Seed(ActionComplaintsEditId, "Complaints", "Edit", "Respond to and Resolve Complaints"),
            Seed(ActionAuditLogListId, "AuditLog", "List", "List Audit Log"),
            Seed(ActionAuditLogViewId, "AuditLog", "View", "View Audit Log Entry"),
            Seed(ActionSettingsViewId, "Settings", "View", "View Settings"),
            Seed(ActionSettingsEditId, "Settings", "Edit", "Edit Settings"),
            Seed(ActionNotificationsListId, "Notifications", "List", "List Notification Campaigns"),
            Seed(ActionNotificationsViewId, "Notifications", "View", "View Notification Campaign"),
            Seed(ActionNotificationsAddId, "Notifications", "Add", "Create and Send Notification Campaigns"),
            Seed(ActionNotificationsEditId, "Notifications", "Edit", "Cancel Notification Campaigns"),
            Seed(ActionSmsOtpViewId, "SmsOtp", "View", "Check SMS status, balance and delivery reports"),
            Seed(ActionSmsOtpAddId, "SmsOtp", "Add", "Send test SMS from BackOffice"),
            Seed(ActionFacilitiesApproveId, "Facilities", "Approve", "Approve parking facility or capacity requests"),
            Seed(ActionFacilitiesDeclineId, "Facilities", "Decline", "Decline parking facility or capacity requests"),
            Seed(ActionLicensesApproveId, "Licenses", "Approve", "Approve driving licenses"),
            Seed(ActionLicensesDeclineId, "Licenses", "Decline", "Decline driving licenses"),
            Seed(ActionWithdrawalsApproveId, "Withdrawals", "Approve", "Approve withdrawal requests"),
            Seed(ActionWithdrawalsDeclineId, "Withdrawals", "Decline", "Decline withdrawal requests"),
            Seed(ActionOrganizationsListId, "Organizations", "List", "List organizations"),
            Seed(ActionOrganizationsViewId, "Organizations", "View", "View organization details"),
            Seed(ActionOrganizationsApproveId, "Organizations", "Approve", "Approve organizations"),
            Seed(ActionOrganizationsDeclineId, "Organizations", "Decline", "Decline organizations"));
    }

    private static BackOfficeMenuAction Seed(Guid id, string menuKey, string actionKey, string displayName)
        => new()
        {
            Id = id,
            MenuKey = menuKey,
            ActionKey = actionKey,
            DisplayName = displayName,
            IsActive = true,
            CreatedAtUtc = SeedTime,
            UpdatedAtUtc = null,
            CreatedBy = null,
            UpdatedBy = null
        };
}