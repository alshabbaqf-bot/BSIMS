using BSIMS.Models;
using BSIMS.Models.Rules;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class RuleVersionConfiguration : IEntityTypeConfiguration<RuleVersion>
{
    public void Configure(EntityTypeBuilder<RuleVersion> builder)
    {
        builder.ToTable("RuleVersions");

        builder.HasIndex(v => new { v.RuleId, v.VersionNumber }).IsUnique();
        builder.Property(v => v.ConfigurationJson).HasColumnType("jsonb");
        builder.Property(v => v.Severity).HasConversion<string>().HasMaxLength(10);
        builder.Property(v => v.ChangeReason).HasMaxLength(300);

        builder.HasOne(v => v.CreatedByUser).WithMany().HasForeignKey(v => v.CreatedByUserId);
    }
}