using BSIMS.Models;
using BSIMS.Models.Audit;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class AuditLogConfiguration : IEntityTypeConfiguration<AuditLog>
{
    public void Configure(EntityTypeBuilder<AuditLog> builder)
    {
        builder.ToTable("AuditLogs");

        builder.Property(l => l.Action).HasMaxLength(50);
        builder.Property(l => l.EntityType).HasMaxLength(50);
        builder.Property(l => l.EntityId).HasMaxLength(50);
        builder.Property(l => l.Outcome).HasConversion<string>().HasMaxLength(20);
        builder.Property(l => l.DetailsJson).HasColumnType("jsonb");

        // The audit log view lists newest entries first.
        builder.HasIndex(l => l.CreatedAt);

        builder.HasOne(l => l.User).WithMany().HasForeignKey(l => l.UserId);
    }
}