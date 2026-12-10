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
