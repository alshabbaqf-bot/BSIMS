using BSIMS.Models;
using BSIMS.Models.Reference;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSIMS.Data.Configurations;

public class StatusConfiguration : IEntityTypeConfiguration<Status>
{
    public void Configure(EntityTypeBuilder<Status> builder)
    {
        builder.ToTable("Statuses");

        // Ids are source state_id values, so the database must not generate them.
        builder.Property(s => s.Id).ValueGeneratedNever();
        builder.Property(s => s.Code).HasMaxLength(50);
        builder.HasIndex(s => s.Code).IsUnique();

        // Statuses 6, 7, 8 and 16 have no confirmed meaning; the InvalidTransition rule excludes them.
        builder.HasData(
            new Status { Id = 1, Code = "NEW" },
            new Status { Id = 2, Code = "ASSIGNED" },
            new Status { Id = 3, Code = "QUARANTINED" },
            new Status { Id = 4, Code = "UNASSIGNED" },
            new Status { Id = 5, Code = "PORT_IN_NEW" },
            new Status { Id = 6, Code = "TEMPORARY_ASSIGN" },
            new Status { Id = 7, Code = "QUARANTINED_REPATRIATED" },
            new Status { Id = 8, Code = "REPATRIATED" },
            new Status { Id = 9, Code = "QUARANTINED_PORT_OUT" },
            new Status { Id = 10, Code = "PORT_OUT" },
            new Status { Id = 11, Code = "SENT_TO_PAIR" },
            new Status { Id = 12, Code = "RELEASED" },
            new Status { Id = 13, Code = "RESERVED" },
            new Status { Id = 14, Code = "RANDOM" },
            new Status { Id = 15, Code = "WORK_IN_PROGRESS" },
            new Status { Id = 16, Code = "RETURNED" },
            new Status { Id = 17, Code = "PORT_IN_TERMINATE" }
        );
    }
}