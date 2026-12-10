using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ParkingApp.Domain;

namespace ParkingApp.Infrastructure.Persistence.Configurations;

public class SystemSettingConfiguration : IEntityTypeConfiguration<SystemSetting>
{
    public void Configure(EntityTypeBuilder<SystemSetting> builder)
    {
        builder.ToTable("SystemSettings");
        builder.HasKey(x => x.Key);
        builder.Property(x => x.Key).HasMaxLength(100);
        builder.Property(x => x.Value).IsRequired().HasMaxLength(500);
    }
}

public class JobRunConfiguration : IEntityTypeConfiguration<JobRun>
{
    public void Configure(EntityTypeBuilder<JobRun> builder)
    {
        builder.ToTable("JobRuns");
        builder.HasKey(x => x.JobKey);
        builder.Property(x => x.JobKey).HasMaxLength(100);
        builder.Property(x => x.Schedule).IsRequired().HasMaxLength(200);
        builder.Property(x => x.LastOutcome).HasMaxLength(20);
        builder.Property(x => x.LastSummary).HasMaxLength(500);
        builder.Property(x => x.LastError).HasMaxLength(1000);
    }
}

public class ParkingChargeRuleConfiguration : IEntityTypeConfiguration<ParkingChargeRule>
{
    public void Configure(EntityTypeBuilder<ParkingChargeRule> builder)
    {
        builder.ToTable("ParkingChargeRules");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.ExtraPriceNpr).HasPrecision(12, 2);

        builder.HasOne(x => x.Facility)
            .WithMany()
            .HasForeignKey(x => x.FacilityId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(x => new { x.FacilityId, x.VehicleType }).IsUnique();

        builder.HasMany(x => x.Slabs)
            .WithOne()
            .HasForeignKey(x => x.RuleId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ParkingChargeSlabConfiguration : IEntityTypeConfiguration<ParkingChargeSlab>
{
    public void Configure(EntityTypeBuilder<ParkingChargeSlab> builder)
    {
        builder.ToTable("ParkingChargeSlabs");
        builder.HasKey(x => x.Id);
        builder.Property(x => x.PriceNpr).HasPrecision(12, 2);
        builder.HasIndex(x => new { x.RuleId, x.UpToMinutes }).IsUnique();
    }
}
