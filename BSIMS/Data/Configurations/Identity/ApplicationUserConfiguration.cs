using BSIMS.Models;
using BSIMS.Models.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> builder)
    {
        builder.ToTable("Users");

        builder.Property(u => u.FullName).HasMaxLength(150);
        builder.HasOne(u => u.CreatedByUser).WithMany().HasForeignKey(u => u.CreatedByUserId);
    }
}