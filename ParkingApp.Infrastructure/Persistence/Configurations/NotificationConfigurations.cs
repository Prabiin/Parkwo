using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkingApp.Domain;

namespace ParkingApp.Infrastructure.Persistence.Configurations;

public class PushDeviceConfiguration : IEntityTypeConfiguration<PushDevice>
{
    public void Configure(EntityTypeBuilder<PushDevice> builder)
    {
        builder.ToTable("PushDevices", t => t.HasCheckConstraint(
            "CK_PushDevices_OneOwner",
            "(\"UserId\" IS NOT NULL AND \"StaffId\" IS NULL) OR (\"UserId\" IS NULL AND \"StaffId\" IS NOT NULL)"));

        builder.HasKey(x => x.Id);

        // FCM tokens are ~160 chars today; leave room for format changes.
        builder.Property(x => x.Token).IsRequired().HasMaxLength(512);
        builder.Property(x => x.DeviceName).HasMaxLength(200);
        builder.Property(x => x.Platform).IsRequired();
        builder.Property(x => x.LastSeenAtUtc).IsRequired();
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        builder.HasIndex(x => x.Token).IsUnique();
        builder.HasIndex(x => x.UserId);
        builder.HasIndex(x => x.StaffId);

        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Staff>().WithMany().HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.ToTable("Notifications", t => t.HasCheckConstraint(
            "CK_Notifications_OneRecipient",
            "(\"UserId\" IS NOT NULL AND \"StaffId\" IS NULL) OR (\"UserId\" IS NULL AND \"StaffId\" IS NOT NULL)"));

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Type).IsRequired();
        builder.Property(x => x.Title).IsRequired().HasMaxLength(150);
        builder.Property(x => x.Body).IsRequired().HasMaxLength(500);
        builder.Property(x => x.DataJson).HasColumnType("jsonb");
        builder.Property(x => x.PushStatus).IsRequired();
        builder.Property(x => x.PushError).HasMaxLength(500);
        builder.Property(x => x.CreatedAtUtc).IsRequired();

        // Inbox reads: newest first per recipient, and the unread badge.
        builder.HasIndex(x => new { x.UserId, x.CreatedAtUtc });
        builder.HasIndex(x => new { x.StaffId, x.CreatedAtUtc });

        // The dispatcher's queue scan only ever looks at undelivered rows.
        builder.HasIndex(x => new { x.PushStatus, x.CreatedAtUtc })
            .HasFilter("\"PushStatus\" IN (1, 2)");

        // Campaign fan-out and grouped multicast both key off this column.
        builder.HasIndex(x => new { x.CampaignId, x.UserId });
        builder.HasIndex(x => new { x.CampaignId, x.StaffId });

        builder.HasOne<User>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Staff>().WithMany().HasForeignKey(x => x.StaffId).OnDelete(DeleteBehavior.Cascade);
    }
}

public class NotificationCampaignConfiguration : IEntityTypeConfiguration<NotificationCampaign>
{
    public void Configure(EntityTypeBuilder<NotificationCampaign> builder)
    {
        builder.ToTable("NotificationCampaigns");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Title).IsRequired().HasMaxLength(NotificationCampaign.MaxTitleLength);
        builder.Property(x => x.Body).IsRequired().HasMaxLength(NotificationCampaign.MaxBodyLength);
        builder.Property(x => x.DataJson).HasColumnType("jsonb");
        builder.Property(x => x.TargetIdsJson).HasColumnType("jsonb");
        builder.Property(x => x.Audience).IsRequired();
        builder.Property(x => x.Status).IsRequired();
        builder.Property(x => x.Error).HasMaxLength(500);

        // The job only looks at due, unclaimed campaigns.
        builder.HasIndex(x => new { x.Status, x.ScheduledAtUtc });

        // Postgres xmin, so a stale job cannot send the same campaign twice.
        builder.Property(x => x.Version).IsRowVersion();
    }
}
