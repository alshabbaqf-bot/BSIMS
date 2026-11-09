using BSIMS.Models;
using BSIMS.Models.Inventory;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class InventoryNumberConfiguration : IEntityTypeConfiguration<InventoryNumber>
{
    public void Configure(EntityTypeBuilder<InventoryNumber> builder)
    {
        builder.ToTable("InventoryNumbers");

        builder.Property(n => n.PhoneNumber).HasMaxLength(20);
        builder.HasIndex(n => n.PhoneNumber).IsUnique();

        builder.HasOne(n => n.CurrentStatus).WithMany().HasForeignKey(n => n.CurrentStatusId);
    }
}