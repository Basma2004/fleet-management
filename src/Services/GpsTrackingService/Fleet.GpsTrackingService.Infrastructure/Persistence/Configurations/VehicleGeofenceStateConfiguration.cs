using Fleet.GpsTrackingService.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Configurations;

public class VehicleGeofenceStateConfiguration : IEntityTypeConfiguration<VehicleGeofenceState>
{
    public void Configure(EntityTypeBuilder<VehicleGeofenceState> builder)
    {
        builder.ToTable("vehicle_geofence_state");

        builder.HasKey(s => new { s.VehicleId, s.GeofenceId });
        builder.Property(s => s.VehicleId).HasColumnName("vehicle_id");
        builder.Property(s => s.GeofenceId).HasColumnName("geofence_id");
        builder.Property(s => s.IsInside).HasColumnName("is_inside").IsRequired();
        builder.Property(s => s.LastChecked).HasColumnName("last_checked").IsRequired();
    }
}
