using BSIMS.Models;
using BSIMS.Models.Anomalies;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class AnomalyNoteConfiguration : IEntityTypeConfiguration<AnomalyNote>
{
    public void Configure(EntityTypeBuilder<AnomalyNote> builder)
    {
        builder.ToTable("AnomalyNotes");

        builder.Property(n => n.NoteText).HasMaxLength(2000);

        builder.HasOne(n => n.CreatedByUser).WithMany().HasForeignKey(n => n.CreatedByUserId);
    }
}