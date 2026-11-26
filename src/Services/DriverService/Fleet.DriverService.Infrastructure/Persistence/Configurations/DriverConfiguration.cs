using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Fleet.DriverService.Domain.Entities;

namespace Fleet.DriverService.Infrastructure.Persistence.Configurations;

public class DriverConfiguration : IEntityTypeConfiguration<Driver>
{
    public void Configure(EntityTypeBuilder<Driver> builder)
    {
        builder.ToTable("drivers");

        builder.HasKey(d => d.Id);
        builder.Property(d => d.Id).HasColumnName("id");

        builder.Property(d => d.TenantId)
            .IsRequired()
            .HasColumnName("tenant_id");

        builder.Property(d => d.FullName)
            .IsRequired()
            .HasMaxLength(200)
            .HasColumnName("full_name");

        builder.Property(d => d.LicenseNumber)
            .IsRequired()
            .HasMaxLength(50)
            .HasColumnName("license_number");

        builder.Property(d => d.LicenseExpiry)
            .IsRequired()
            .HasColumnType("date")
            .HasColumnName("license_expiry");

        builder.Property(d => d.Phone)
            .HasMaxLength(30)
            .HasColumnName("phone");

        builder.Property(d => d.Email)
            .HasMaxLength(255)
            .HasColumnName("email");

        // Store enum as readable text (migration-safe if enum order ever changes)
        builder.Property(d => d.Status)
            .IsRequired()
            .HasConversion<string>()
            .HasMaxLength(20)
            .HasColumnName("status");

        builder.Property(d => d.IsActive)
            .IsRequired()
            .HasDefaultValue(true)
            .HasColumnName("is_active");

        builder.Property(d => d.CreatedBy)
            .HasMaxLength(100)
            .HasColumnName("created_by");

        builder.Property(d => d.UpdatedBy)
            .HasMaxLength(100)
            .HasColumnName("updated_by");

        builder.Property(d => d.CreatedAt)
            .IsRequired()
            .HasColumnName("created_at");

        builder.Property(d => d.UpdatedAt)
            .IsRequired()
            .HasColumnName("updated_at");

        // Multi-tenant uniqueness constraint on LicenseNumber (DRV-04)
        builder.HasIndex(d => new { d.TenantId, d.LicenseNumber })
            .IsUnique()
            .HasDatabaseName("ix_drivers_tenant_license");

        // Composite index for fast availability and tenant list queries
        builder.HasIndex(d => new { d.TenantId, d.IsActive, d.Status })
            .HasDatabaseName("ix_drivers_tenant_active_status");
    }
}
