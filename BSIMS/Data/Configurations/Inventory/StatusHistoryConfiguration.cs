using BSIMS.Models;
using BSIMS.Models.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class StatusHistoryConfiguration : IEntityTypeConfiguration<StatusHistory>
{
    public void Configure(EntityTypeBuilder<StatusHistory> builder)
    {
        builder.ToTable("StatusHistory");

        builder.HasIndex(h => h.SourceAuditId).IsUnique();
        builder.Property(h => h.CustomerId).HasMaxLength(50);
        builder.Property(h => h.PoolType).HasMaxLength(30);

        // Reads one number's history in lifecycle order; also serves as the InventoryNumberId FK index.
        builder.HasIndex(h => new { h.InventoryNumberId, h.ChangedAt, h.SourceAuditId });

        builder.HasOne(h => h.InventoryNumber).WithMany(n => n.History).HasForeignKey(h => h.InventoryNumberId);
        builder.HasOne(h => h.Status).WithMany().HasForeignKey(h => h.StatusId);
        builder.HasOne(h => h.NumberType).WithMany().HasForeignKey(h => h.NumberTypeId);
        builder.HasOne(h => h.ImportBatch).WithMany().HasForeignKey(h => h.ImportBatchId);
    }
}