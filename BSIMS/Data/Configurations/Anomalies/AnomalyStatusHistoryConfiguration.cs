using BSIMS.Models;
using BSIMS.Models.Anomalies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class AnomalyStatusHistoryConfiguration : IEntityTypeConfiguration<AnomalyStatusHistory>
{
    public void Configure(EntityTypeBuilder<AnomalyStatusHistory> builder)
    {
        builder.ToTable("AnomalyStatusHistory");

        builder.Property(s => s.PreviousStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.NewStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(s => s.Reason).HasMaxLength(500);

        builder.HasOne(s => s.ChangedByUser).WithMany().HasForeignKey(s => s.ChangedByUserId);
    }
}