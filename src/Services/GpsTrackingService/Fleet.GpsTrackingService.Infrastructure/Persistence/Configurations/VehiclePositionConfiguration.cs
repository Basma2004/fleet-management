using Fleet.GpsTrackingService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Configurations;

public class VehiclePositionConfiguration : IEntityTypeConfiguration<VehiclePosition>
{
    public void Configure(EntityTypeBuilder<VehiclePosition> builder)
    {
        builder.ToTable("vehicle_positions");

        builder.HasKey(v => v.VehicleId);
        builder.Property(v => v.VehicleId).HasColumnName("vehicle_id");
        builder.Property(v => v.TenantId).HasColumnName("tenant_id").IsRequired();
        builder.Property(v => v.Lat).HasColumnName("lat").IsRequired();
        builder.Property(v => v.Lon).HasColumnName("lon").IsRequired();
        builder.Property(v => v.SpeedKph).HasColumnName("speed_kph");
        builder.Property(v => v.Heading).HasColumnName("heading");
        builder.Property(v => v.Ignition).HasColumnName("ignition");
        builder.Property(v => v.LastUpdated).HasColumnName("last_updated").IsRequired();

        builder.Property(v => v.Location)
            .HasColumnName("location")
            .HasColumnType("geography (point, 4326)")
            .IsRequired();

        builder.Ignore(v => v.IsStale);

        builder.HasIndex(v => v.Location)
            .HasMethod("gist")
            .HasDatabaseName("idx_vehicle_positions_location");

        builder.HasIndex(v => v.TenantId)
            .HasDatabaseName("idx_vehicle_positions_tenant");
    }
}
