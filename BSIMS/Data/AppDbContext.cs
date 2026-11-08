using BSIMS.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BSIMS.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<ApplicationUser>(options)
{
    // Reference data
    public DbSet<Status> Statuses => Set<Status>();
    public DbSet<NumberType> NumberTypes => Set<NumberType>();
    public DbSet<AllowedTransition> AllowedTransitions => Set<AllowedTransition>();

    // Inventory data
    public DbSet<InventoryNumber> InventoryNumbers => Set<InventoryNumber>();
    public DbSet<StatusHistory> StatusHistory => Set<StatusHistory>();

    // Import
    public DbSet<ImportBatch> ImportBatches => Set<ImportBatch>();
    public DbSet<ImportRowError> ImportRowErrors => Set<ImportRowError>();
    
    protected override void OnModelCreating(ModelBuilder builder)
    {
        // Identity mappings must be configured before they are customized below.
        base.OnModelCreating(builder);

        builder.Entity<ApplicationUser>(entity =>
        {
            entity.ToTable("Users");
            entity.Property(u => u.FullName).HasMaxLength(150);
            entity.HasOne(u => u.CreatedByUser)
                .WithMany()
                .HasForeignKey(u => u.CreatedByUserId);
        });

        // Drop the AspNet prefix. Claims, logins, tokens and role claims are unused but required by Identity.
        builder.Entity<IdentityRole>().ToTable("Roles");
        builder.Entity<IdentityUserRole<string>>().ToTable("UserRoles");
        builder.Entity<IdentityUserClaim<string>>().ToTable("UserClaims");
        builder.Entity<IdentityUserLogin<string>>().ToTable("UserLogins");
        builder.Entity<IdentityUserToken<string>>().ToTable("UserTokens");
        builder.Entity<IdentityRoleClaim<string>>().ToTable("RoleClaims");
        
        // Applies every IEntityTypeConfiguration in Data/Configurations.
        builder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // Users and history are deactivated, never deleted, so no relationship may cascade.
        foreach (var foreignKey in builder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            foreignKey.DeleteBehavior = DeleteBehavior.Restrict;
        }
    }
}