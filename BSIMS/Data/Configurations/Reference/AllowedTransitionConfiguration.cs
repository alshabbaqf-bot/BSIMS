using BSIMS.Models;
using BSIMS.Models.Reference;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class AllowedTransitionConfiguration : IEntityTypeConfiguration<AllowedTransition>
{
    public void Configure(EntityTypeBuilder<AllowedTransition> builder)
    {
        builder.ToTable("AllowedTransitions");

        builder.Property(t => t.Notes).HasMaxLength(300);
        builder.HasIndex(t => new { t.FromStatusId, t.ToStatusId }).IsUnique();

        builder.HasOne(t => t.FromStatus).WithMany().HasForeignKey(t => t.FromStatusId);
        builder.HasOne(t => t.ToStatus).WithMany().HasForeignKey(t => t.ToStatusId);
    }
}