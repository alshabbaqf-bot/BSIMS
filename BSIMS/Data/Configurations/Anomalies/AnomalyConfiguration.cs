using BSIMS.Models;
using BSIMS.Models.Anomalies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class AnomalyConfiguration : IEntityTypeConfiguration<Anomaly>
{
    public void Configure(EntityTypeBuilder<Anomaly> builder)
    {
        builder.ToTable("Anomalies");

        builder.Property(a => a.EvidenceJson).HasColumnType("jsonb");
        builder.Property(a => a.WorkflowStatus).HasConversion<string>().HasMaxLength(20);

        builder.Property(a => a.DeduplicationKey).HasMaxLength(200);
        builder.HasIndex(a => a.DeduplicationKey).IsUnique();

        // Supports the anomaly list (filter by status, newest first) and the dashboard.
        builder.HasIndex(a => new { a.WorkflowStatus, a.DetectedAt });
        builder.HasIndex(a => a.InventoryNumberId);

        // A uint row version is mapped by Npgsql to the xmin system column; no column is added.
        builder.Property(a => a.Version).IsRowVersion();

        builder.HasOne(a => a.InventoryNumber).WithMany().HasForeignKey(a => a.InventoryNumberId);
        builder.HasOne(a => a.RuleVersion).WithMany().HasForeignKey(a => a.RuleVersionId);
        builder.HasOne(a => a.DetectionRun).WithMany().HasForeignKey(a => a.DetectionRunId);
        builder.HasOne(a => a.StartHistory).WithMany().HasForeignKey(a => a.StartHistoryId);
        builder.HasOne(a => a.TriggerHistory).WithMany().HasForeignKey(a => a.TriggerHistoryId);

        builder.HasMany(a => a.Notes).WithOne(n => n.Anomaly).HasForeignKey(n => n.AnomalyId);
        builder.HasMany(a => a.StatusChanges).WithOne(s => s.Anomaly).HasForeignKey(s => s.AnomalyId);
    }
}