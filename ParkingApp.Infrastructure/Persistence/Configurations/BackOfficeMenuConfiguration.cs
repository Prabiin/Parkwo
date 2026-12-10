using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkingApp.Domain.BackOffice.Menu;

namespace ParkingApp.Infrastructure.Persistence.Configurations;

public class BackOfficeMenuConfiguration : IEntityTypeConfiguration<BackOfficeMenu>
{
    // Random GUIDs for seed data
    private static readonly Guid MenuDashboardId = new("a1f5c3e2-8b4d-4f9a-9c2e-7d6b5a4c3e1f");
    private static readonly Guid MenuAccessControlId = new("b2e6d4f3-9c5e-4a8b-8d3f-6c7a5b4e2d1f");
    private static readonly Guid MenuRoleId = new("c3d7e5f4-8d6f-4b9c-7e4a-5b8c6d7e4f3a");
    private static readonly Guid MenuUserId = new("d4e8f6a5-7e7a-4c8d-6f5b-4a9d7c8e5f2b");

    // Top-level menus added after the initial RBAC rollout
    private static readonly Guid MenuStaffManagementId = new("e7c39a86-6d5f-4b1e-8a92-3f4b5c6d7e8a");
    private static readonly Guid MenuPaidParkingsId = new("f8d4ab97-7e60-4c2f-9ba3-4a5c6d7e8f9b");
    private static readonly Guid MenuRidersManagementId = new("09e5bca8-8f71-4d30-acb4-5b6d7e8f9a0c");
    private static readonly Guid MenuFreeParkingsId = new("1af6cdb9-9082-4e41-bdc5-6c7e8f9a0b1d");

    // Child menus added after the initial RBAC rollout
    private static readonly Guid MenuFacilitiesId = new("2b07deca-a193-4f52-ced6-7d8f9a0b1c2e");
    private static readonly Guid MenuProvidersId = new("3c18efdb-b2a4-4063-dfe7-8e9a0b1c2d3f");
    private static readonly Guid MenuLicensesId = new("4d29f0ec-c3b5-4174-e0f8-9fab1c2d3e40");
    private static readonly Guid MenuRidersId = new("5e3a01fd-d4c6-4285-f109-ab0c1d2e3f51");

    // Owner withdrawals (payout review queue)
    private static readonly Guid MenuWithdrawalsId = new("12378130-695c-41ed-a7fd-21a29159b96b");

    // Insight, content and operations menus. Promotions and Complaints are
    // placeholders: the menu and its permissions exist so roles
    // can be prepared, but the pages behind them are not built yet.
    private static readonly Guid MenuBookingsId = new("87b613b4-20c9-4d76-b134-94cf3b6eb3fa");
    private static readonly Guid MenuTransactionsId = new("f35c0f34-4fea-49fd-9373-e1127118e69d");
    private static readonly Guid MenuPaymentsId = new("991d76f7-0f2d-4438-ac77-76b04021551c");
    private static readonly Guid MenuOverstayPaymentsId = new("54c5667f-eca2-46fc-a2de-4a8c9248418b");
    private static readonly Guid MenuReviewsId = new("e17bd229-c70d-4523-b44d-abdd823ad505");
    private static readonly Guid MenuBannersId = new("dd9d67da-3070-45c7-ab16-3624f27dd76b");
    private static readonly Guid MenuPromotionsId = new("11154553-5ded-469a-bcb9-b8cfa8caf3fc");
    private static readonly Guid MenuComplaintsId = new("cd69a848-e120-4145-97f5-82d2fb2735e7");
    private static readonly Guid MenuAuditLogId = new("5534962f-7844-4782-9a99-ff28787aacd8");
    private static readonly Guid MenuSettingsId = new("84e39e05-07bd-4c3e-8c84-c9fa3f80bb1a");

    // Settings sub-pages.
    private static readonly Guid MenuParkingChargeRulesId = new("1d9b4e27-6a5c-4f83-b0e2-7c4a9d6f3e15");
    private static readonly Guid MenuDefaultValuesId = new("3f6a1c52-8d47-4e1b-9a63-2c5e7b9d0f14");
    private static readonly Guid MenuRateCalculatorId = new("6b2e9d71-4c08-4f35-b1a7-8e3d5f2c6a90");
    private static readonly Guid MenuJobStatusId = new("a4c7e2f9-1b36-4d58-8e0a-5f9b3c6d2e71");
    private static readonly Guid MenuNotificationsId = new("b6f9e0d5-6c11-4b9f-9f2d-2e8a1c7b5a36");
    private static readonly Guid MenuSmsOtpId = new("7a1c2d3e-4f50-4b61-8c72-93d4e5f60718");
    private static readonly Guid MenuOrganizationsId = new("8b2d3e4f-5061-4d72-8e93-a4f5b6071829");

    private static readonly DateTimeOffset SeedTime = new(1970, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public void Configure(EntityTypeBuilder<BackOfficeMenu> builder)
    {
        builder.ToTable("BackOfficeMenus");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Key)
            .IsRequired()
            .HasMaxLength(100);

        builder.Property(x => x.Title)
            .IsRequired()
            .HasMaxLength(200);

        builder.Property(x => x.Route)
            .HasMaxLength(500);

        builder.Property(x => x.Icon)
            .HasMaxLength(100);

        builder.Property(x => x.SortOrder)
            .IsRequired();

        builder.HasIndex(x => x.Key)
            .IsUnique();

        builder.HasOne(x => x.ParentMenu)
            .WithMany(x => x.Children)
            .HasForeignKey(x => x.ParentMenuId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Actions)
            .WithOne(x => x.Menu)
            .HasForeignKey(x => x.MenuKey)
            .HasPrincipalKey(x => x.Key)
            .OnDelete(DeleteBehavior.Cascade);

        // Seed data
        builder.HasData(
            new BackOfficeMenu
            {
                Id = MenuDashboardId,
                Key = "Dashboard",
                Title = "Dashboard",
                Route = "/dashboard",
                Icon = "dashboard",
                SortOrder = 1,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuAccessControlId,
                Key = "AccessControl",
                Title = "Access Control",
                Route = null,
                Icon = "person",
                SortOrder = 2,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuRoleId,
                Key = "Role",
                Title = "Role Management",
                Route = "/access-control/role",
                Icon = "badge",
                SortOrder = 1,
                ParentMenuId = MenuAccessControlId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuUserId,
                Key = "User",
                Title = "User Management",
                Route = "/access-control/user",
                Icon = "group",
                SortOrder = 2,
                ParentMenuId = MenuAccessControlId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuStaffManagementId,
                Key = "StaffManagement",
                Title = "Staff Management",
                Route = "/staff",
                Icon = "staff",
                SortOrder = 3,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuPaidParkingsId,
                Key = "PaidParkings",
                Title = "Paid Parkings",
                Route = null,
                Icon = "building",
                SortOrder = 4,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuRidersManagementId,
                Key = "RidersManagement",
                Title = "Riders Management",
                Route = null,
                Icon = "motorcycle",
                SortOrder = 5,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuFreeParkingsId,
                Key = "FreeParkings",
                Title = "Free Parkings",
                Route = "/free-parkings",
                Icon = "parking",
                SortOrder = 6,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuFacilitiesId,
                Key = "Facilities",
                Title = "Paid Parking Facility",
                Route = "/paid-parkings/facilities",
                Icon = "building",
                SortOrder = 1,
                ParentMenuId = MenuPaidParkingsId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuProvidersId,
                Key = "Providers",
                Title = "Parking Facility Providers",
                Route = "/paid-parkings/providers",
                Icon = "users",
                SortOrder = 2,
                ParentMenuId = MenuPaidParkingsId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuLicensesId,
                Key = "Licenses",
                Title = "Licenses",
                Route = "/riders/licenses",
                Icon = "file",
                SortOrder = 1,
                ParentMenuId = MenuRidersManagementId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuRidersId,
                Key = "Riders",
                Title = "Riders",
                Route = "/riders/riders",
                Icon = "motorcycle",
                SortOrder = 2,
                ParentMenuId = MenuRidersManagementId,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            new BackOfficeMenu
            {
                Id = MenuWithdrawalsId,
                Key = "Withdrawals",
                Title = "Withdrawals",
                Route = "/withdrawals",
                Icon = "payments",
                SortOrder = 7,
                ParentMenuId = null,
                CreatedAtUtc = SeedTime,
                UpdatedAtUtc = null,
                CreatedBy = null,
                UpdatedBy = null
            },
            Seed(MenuBookingsId, "Bookings", "Bookings", "/bookings", "calendar", 8),
            Seed(MenuTransactionsId, "Transactions", "Transactions", null, "receipt", 9),
            Seed(MenuPaymentsId, "Payments", "Payments", "/transactions/payments", "payments", 1, MenuTransactionsId),
            Seed(MenuOverstayPaymentsId, "OverstayPayments", "Overstay Payments", "/transactions/overstay-payments", "timer", 2, MenuTransactionsId),
            Seed(MenuReviewsId, "Reviews", "Reviews", "/reviews", "star", 10),
            Seed(MenuBannersId, "Banners", "Banners", "/banners", "image", 11),
            Seed(MenuPromotionsId, "Promotions", "Promotions", "/promotions", "tag", 12),
            Seed(MenuComplaintsId, "Complaints", "Complaints", "/complaints", "flag", 13),
            Seed(MenuAuditLogId, "AuditLog", "Audit Log", "/audit-log", "history", 14),
            Seed(MenuSettingsId, "Settings", "Settings", null, "settings", 15),
            Seed(MenuParkingChargeRulesId, "ParkingChargeRules", "Parking Charge Rules", "/settings/parking-charge-rules", "price", 1, MenuSettingsId),
            Seed(MenuDefaultValuesId, "DefaultValues", "Default Values", "/settings/default-values", "tune", 3, MenuSettingsId),
            Seed(MenuRateCalculatorId, "RateCalculator", "Rate Calculator", "/settings/rate-calculator", "calculate", 2, MenuSettingsId),
            Seed(MenuJobStatusId, "JobStatus", "Job Status", "/settings/jobs", "schedule", 4, MenuSettingsId),
            Seed(MenuNotificationsId, "Notifications", "Notifications", "/notifications", "notification", 16),
            Seed(MenuSmsOtpId, "SmsOtp", "SMS / OTP", "/sms-otp", "sms", 17),
            Seed(MenuOrganizationsId, "Organizations", "Organizations", "/organizations", "organization", 18));
    }

    private static BackOfficeMenu Seed(
        Guid id, string key, string title, string? route, string icon, int sortOrder, Guid? parentMenuId = null)
        => new()
        {
            Id = id,
            Key = key,
            Title = title,
            Route = route,
            Icon = icon,
            SortOrder = sortOrder,
            ParentMenuId = parentMenuId,
            CreatedAtUtc = SeedTime,
            UpdatedAtUtc = null,
            CreatedBy = null,
            UpdatedBy = null
        };
}