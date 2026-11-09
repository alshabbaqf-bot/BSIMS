using BSIMS.Models;
using BSIMS.Models.Import;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class ImportBatchConfiguration : IEntityTypeConfiguration<ImportBatch>
{
    public void Configure(EntityTypeBuilder<ImportBatch> builder)
    {
        builder.ToTable("ImportBatches");

        builder.Property(b => b.FileName).HasMaxLength(255);
        builder.Property(b => b.FileHash).HasMaxLength(64);
        builder.Property(b => b.ImportStatus).HasConversion<string>().HasMaxLength(20);
        builder.Property(b => b.ErrorMessage).HasMaxLength(1000);

        // Not unique: a failed import of the same file may be retried.
        builder.HasIndex(b => b.FileHash);

        builder.HasOne(b => b.ImportedByUser).WithMany().HasForeignKey(b => b.ImportedByUserId);
        builder.HasMany(b => b.RowErrors).WithOne(e => e.ImportBatch).HasForeignKey(e => e.ImportBatchId);
    }
}