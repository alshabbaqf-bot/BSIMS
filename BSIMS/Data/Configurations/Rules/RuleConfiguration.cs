using BSIMS.Models;
using BSIMS.Models.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class RuleConfiguration : IEntityTypeConfiguration<Rule>
{
    public void Configure(EntityTypeBuilder<Rule> builder)
    {
        builder.ToTable("Rules");

        builder.Property(r => r.RuleCode).HasMaxLength(50);
        builder.HasIndex(r => r.RuleCode).IsUnique();
        builder.Property(r => r.Name).HasMaxLength(150);
        builder.Property(r => r.RuleType).HasConversion<string>().HasMaxLength(50);
        builder.Property(r => r.Description).HasMaxLength(500);

        builder.HasOne(r => r.CreatedByUser).WithMany().HasForeignKey(r => r.CreatedByUserId);
        builder.HasMany(r => r.Versions).WithOne(v => v.Rule).HasForeignKey(v => v.RuleId);
    }
}