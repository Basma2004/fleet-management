using Fleet.GpsTrackingService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Configurations;

public class GeofenceConfiguration : IEntityTypeConfiguration<Geofence>
{
    public void Configure(EntityTypeBuilder<Geofence> builder)
    {
        builder.ToTable("geofences");

        builder.HasKey(g => g.Id);
        builder.Property(g => g.Id).HasColumnName("id");
        builder.Property(g => g.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(g => g.Name).HasColumnName("name").HasMaxLength(200).IsRequired();

        builder.Property(g => g.Boundary)
            .HasColumnName("boundary")
            .HasColumnType("geography (polygon, 4326)")
            .IsRequired();

        builder.Property(g => g.Active).HasColumnName("active").HasDefaultValue(true);
        builder.Property(g => g.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(g => g.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.Ignore(g => g.DomainEvents);

        builder.HasIndex(g => g.Boundary)
            .HasMethod("gist")
            .HasDatabaseName("idx_geofences_boundary");

        builder.HasIndex(g => new { g.TenantId, g.Active })
            .HasDatabaseName("idx_geofences_tenant_active");
    }
}
