using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ParkingApp.Application.Common.Interfaces;
using ParkingApp.Domain;
using ParkingApp.Domain.BackOffice.Audit;
using ParkingApp.Domain.BackOffice.Menu;
using ParkingApp.Domain.BackOffice.Role;

namespace ParkingApp.Infrastructure.Persistence;

public class ApplicationDbContext : DbContext, IApplicationDbContext
{
    public ApplicationDbContext(
        DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<User> Users => Set<User>();
    public DbSet<Otp> Otps => Set<Otp>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<DrivingLicense> DrivingLicenses => Set<DrivingLicense>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<UserOrganization> UserOrganizations => Set<UserOrganization>();
    public DbSet<ParkingProvider> ParkingProviders => Set<ParkingProvider>();
    public DbSet<ParkingFacility> ParkingFacilities => Set<ParkingFacility>();
    public DbSet<ParkingFacilityImage> ParkingFacilityImages => Set<ParkingFacilityImage>();
    public DbSet<ParkingFacilityReview> ParkingFacilityReviews => Set<ParkingFacilityReview>();
    public DbSet<FreeParkingFacility> FreeParkingFacilities => Set<FreeParkingFacility>();
    public DbSet<FreeParkingFacilityImage> FreeParkingFacilityImages => Set<FreeParkingFacilityImage>();
    public DbSet<BackOfficeUser> BackOfficeUsers => Set<BackOfficeUser>();
    public DbSet<Staff> Staffs => Set<Staff>();
    public DbSet<StaffRefreshToken> StaffRefreshTokens => Set<StaffRefreshToken>();
    public DbSet<Booking> Bookings => Set<Booking>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<OverstayPayment> OverstayPayments => Set<OverstayPayment>();
    public DbSet<SavedParking> SavedParkings => Set<SavedParking>();
    public DbSet<WithdrawalRequest> WithdrawalRequests => Set<WithdrawalRequest>();
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<JobRun> JobRuns => Set<JobRun>();
    public DbSet<ParkingChargeRule> ParkingChargeRules => Set<ParkingChargeRule>();
    public DbSet<ParkingChargeSlab> ParkingChargeSlabs => Set<ParkingChargeSlab>();
    public DbSet<Banner> Banners => Set<Banner>();
    public DbSet<PushDevice> PushDevices => Set<PushDevice>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationCampaign> NotificationCampaigns => Set<NotificationCampaign>();

    // BackOffice RBAC
    public DbSet<BackOfficeMenu> BackOfficeMenus => Set<BackOfficeMenu>();
    public DbSet<BackOfficeMenuAction> BackOfficeMenuActions => Set<BackOfficeMenuAction>();
    public DbSet<BackOfficeRole> BackOfficeRoles => Set<BackOfficeRole>();
    public DbSet<BackOfficeUserRole> BackOfficeUserRoles => Set<BackOfficeUserRole>();
    public DbSet<BackOfficeRoleMenuAction> BackOfficeRoleMenuActions => Set<BackOfficeRoleMenuAction>();
    public DbSet<BackOfficeAuditLog> BackOfficeAuditLogs => Set<BackOfficeAuditLog>();

    public void Detach(object entity) => Entry(entity).State = EntityState.Detached;

    public async Task<IDbContextTransaction> BeginSerializableTransactionAsync(
        CancellationToken cancellationToken = default)
        => await Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable, cancellationToken);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);
    }
}