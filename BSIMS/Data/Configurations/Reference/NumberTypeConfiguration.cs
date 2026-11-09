using BSIMS.Models;
using BSIMS.Models.Reference;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class NumberTypeConfiguration : IEntityTypeConfiguration<NumberType>
{
    public void Configure(EntityTypeBuilder<NumberType> builder)
    {
        builder.ToTable("NumberTypes");

        // Ids are source BTC_NUM_TYPE values (0 is valid), so the database must not generate them.
        builder.Property(t => t.Id).ValueGeneratedNever();
        builder.Property(t => t.Name).HasMaxLength(60);
        builder.Property(t => t.LineCategory).HasConversion<string>().HasMaxLength(20);

        builder.HasData(
            new NumberType { Id = 0, Name = "Postpaid", LineCategory = LineCategory.Mobile },
            new NumberType { Id = 1, Name = "Prepaid", LineCategory = LineCategory.Mobile },
            new NumberType { Id = 2, Name = "FlexiFree", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 3, Name = "PSTN", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 4, Name = "Voice Mail", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 5, Name = "Dummy", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 6, Name = "eFax", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 7, Name = "ISDN", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 11, Name = "TollFree National", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 12, Name = "TollFree International Outgoing", LineCategory = LineCategory.FixedLine },
            new NumberType { Id = 13, Name = "TollFree International Incoming", LineCategory = LineCategory.FixedLine }
        );
    }
}