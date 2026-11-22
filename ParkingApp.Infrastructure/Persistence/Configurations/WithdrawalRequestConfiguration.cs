using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkingApp.Domain;

namespace ParkingApp.Infrastructure.Persistence.Configurations;

public class WithdrawalRequestConfiguration : IEntityTypeConfiguration<WithdrawalRequest>
{
    public void Configure(EntityTypeBuilder<WithdrawalRequest> builder)
    {
        builder.ToTable("WithdrawalRequests");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.EarningsUntilUtc).IsRequired();
        builder.Property(x => x.BookingRevenueNpr).HasPrecision(12, 2);
        builder.Property(x => x.OverstayRevenueNpr).HasPrecision(12, 2);
        builder.Property(x => x.PlatformFeeNpr).HasPrecision(12, 2);
        builder.Property(x => x.EarningsNpr).HasPrecision(12, 2);
        builder.Property(x => x.TransferFeeNpr).HasPrecision(12, 2);
        builder.Property(x => x.NetPayoutNpr).HasPrecision(12, 2);

        builder.Property(x => x.BankName).IsRequired().HasMaxLength(100);
        builder.Property(x => x.BranchName).HasMaxLength(100);
        builder.Property(x => x.AccountName).IsRequired().HasMaxLength(150);
        builder.Property(x => x.AccountNumber).IsRequired().HasMaxLength(30);
        builder.Property(x => x.ReviewNote).HasMaxLength(500);
        builder.Property(x => x.BankReference).HasMaxLength(100);
        builder.Property(x => x.FailureReason).HasMaxLength(500);

        // Postgres' xmin system column as the concurrency token: BackOffice and
        // the job can never both move the same request.
        builder.Property(x => x.Version).IsRowVersion();

        builder.Ignore(x => x.IsOpen);

        builder.HasOne(x => x.Provider)
            .WithMany()
            .HasForeignKey(x => x.ProviderId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(x => new { x.Status, x.RequestedAtUtc });

        // One open request per provider (Requested, Approved, Processing,
        // SentToBank). A double tap that slips past the handler's own check
        // hits this index instead of creating a second request.
        builder.HasIndex(x => x.ProviderId)
            .IsUnique()
            .HasFilter("\"Status\" IN (1, 2, 4, 5)")
            .HasDatabaseName("IX_WithdrawalRequests_OneOpenPerProvider");

        builder.HasIndex(x => new { x.ProviderId, x.RequestedAtUtc });
    }
}
