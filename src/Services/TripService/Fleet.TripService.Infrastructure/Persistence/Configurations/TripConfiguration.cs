using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using System.Text.Json;
using Fleet.TripService.Domain.ValueObjects;
namespace Fleet.TripService.Infrastructure.Persistence.Configurations;

public class TripConfiguration : IEntityTypeConfiguration<Trip>
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };
    public void Configure(EntityTypeBuilder<Trip> builder)
    {
        builder.ToTable("trips");

        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("id");
        builder.Property(t => t.TenantId).HasColumnName("tenant_id").IsRequired();

        builder.Property(t => t.TripType)
            .HasColumnName("trip_type")
            .HasConversion<string>()
            .HasMaxLength(32)
            .HasDefaultValue(TripType.Scheduled)
            .IsRequired();

        builder.Property(t => t.Origin)
            .HasColumnName("origin")
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<Location>(v, JsonOptions)!)
            .IsRequired();

        builder.Property(t => t.Destination)
            .HasColumnName("destination")
            .HasColumnType("jsonb")
            .HasConversion(
                v => JsonSerializer.Serialize(v, JsonOptions),
                v => JsonSerializer.Deserialize<Location>(v, JsonOptions)!)
            .IsRequired();
        builder.Property(t => t.PlannedStart).HasColumnName("planned_start").IsRequired();
        builder.Property(t => t.PlannedEnd).HasColumnName("planned_end").IsRequired();
        builder.Property(t => t.ActualStart).HasColumnName("actual_start");
        builder.Property(t => t.ActualEnd).HasColumnName("actual_end");

        builder.Property(t => t.Status)
            .HasColumnName("status")
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(t => t.DriverId).HasColumnName("driver_id");
        builder.Property(t => t.VehicleId).HasColumnName("vehicle_id");
        builder.Property(t => t.RequiredVehicleType).HasColumnName("required_vehicle_type").HasMaxLength(64);
        builder.Property(t => t.DistanceKm).HasColumnName("distance_km").HasPrecision(12, 3);
        builder.Property(t => t.DurationMinutes).HasColumnName("duration_minutes");

        builder.Property(t => t.StationarySince).HasColumnName("stationary_since");
        builder.Property(t => t.LastIgnitionState).HasColumnName("last_ignition_state");

        builder.Property(t => t.CreatedBy).HasColumnName("created_by").HasMaxLength(128);
        builder.Property(t => t.UpdatedBy).HasColumnName("updated_by").HasMaxLength(128);
        builder.Property(t => t.CreatedAt).HasColumnName("created_at").IsRequired();
        builder.Property(t => t.UpdatedAt).HasColumnName("updated_at").IsRequired();

        builder.Ignore(t => t.DomainEvents);

        builder.HasIndex(t => new { t.TenantId, t.Status })
            .HasDatabaseName("ix_trips_tenant_status");

        builder.HasIndex(t => new { t.DriverId, t.PlannedStart, t.PlannedEnd })
            .HasDatabaseName("ix_trips_driver_window");

        builder.HasIndex(t => new { t.VehicleId, t.PlannedStart, t.PlannedEnd })
            .HasDatabaseName("ix_trips_vehicle_window");

        builder.HasIndex(t => new { t.VehicleId, t.TenantId, t.Status })
            .HasFilter("status = 'InProgress'")
            .HasDatabaseName("ix_trips_vehicle_active");
    }
}
