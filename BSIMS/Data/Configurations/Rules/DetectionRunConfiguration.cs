using BSIMS.Models;
using BSIMS.Models.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class DetectionRunConfiguration : IEntityTypeConfiguration<DetectionRun>
{
    public void Configure(EntityTypeBuilder<DetectionRun> builder)
    {
        builder.ToTable("DetectionRuns");

        builder.Property(d => d.TriggerType).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.RunStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(d => d.ErrorMessage).HasMaxLength(1000);

        builder.HasOne(d => d.ImportBatch).WithMany().HasForeignKey(d => d.ImportBatchId);
        builder.HasOne(d => d.StartedByUser).WithMany().HasForeignKey(d => d.StartedByUserId);
    }
}