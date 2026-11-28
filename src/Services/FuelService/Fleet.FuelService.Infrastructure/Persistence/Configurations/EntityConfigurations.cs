using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Fleet.FuelService.Infrastructure.Persistence.Configurations;

public class ObdReadingConfiguration : IEntityTypeConfiguration<ObdReading>
{
    public void Configure(EntityTypeBuilder<ObdReading> builder)
    {
        builder.ToTable("obd_readings");
        // Use ReadingId as the primary key (integer), ignore the inherited Guid Id
        builder.HasKey(r => r.ReadingId);
        builder.Property(r => r.ReadingId).HasColumnName("reading_id").ValueGeneratedNever();
        builder.Ignore(r => r.Id);
        builder.Ignore(r => r.CreatedAt);
        builder.Ignore(r => r.UpdatedAt);
        builder.Property(r => r.TenantVehicleId).HasColumnName("tenant_vehicle_id");
        builder.Property(r => r.DeviceVehicleId).HasColumnName("device_vehicle_id");
        builder.Property(r => r.TenantId).HasColumnName("tenant_id");
        builder.Property(r => r.Ts).HasColumnName("ts");
        builder.Property(r => r.DistanceKm).HasColumnName("distance_km");
        builder.Property(r => r.AvgSpeed).HasColumnName("avg_speed");
        builder.Property(r => r.IdleRatio).HasColumnName("idle_ratio");
        builder.Property(r => r.LoadFactor).HasColumnName("load_factor");
        builder.Property(r => r.AmbientTemp).HasColumnName("ambient_temp");
        builder.Property(r => r.HarshEvents).HasColumnName("harsh_events");
        builder.Property(r => r.Lp100).HasColumnName("lp100");
        builder.Property(r => r.ParkedDropL).HasColumnName("parked_drop_l");
        builder.Property(r => r.FuelUsedL).HasColumnName("fuel_used_l");
        builder.Property(r => r.IsProcessed).HasColumnName("is_processed").HasDefaultValue(false);
        builder.Property(r => r.IngestedAt).HasColumnName("ingested_at");
    }
}

public class FuelAlertConfiguration : IEntityTypeConfiguration<FuelAlert>
{
    public void Configure(EntityTypeBuilder<FuelAlert> builder)
    {
        builder.ToTable("fuel_alerts");
        builder.HasKey(a => a.AlertId);
        builder.Property(a => a.AlertId).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Ignore(a => a.Id);
        builder.Ignore(a => a.UpdatedAt);
        builder.Property(a => a.TenantVehicleId).HasColumnName("tenant_vehicle_id");
        builder.Property(a => a.DeviceVehicleId).HasColumnName("device_vehicle_id");
        builder.Property(a => a.TenantId).HasColumnName("tenant_id");
        builder.Property(a => a.ReadingId).HasColumnName("reading_id");
        builder.Property(a => a.DetectedAt).HasColumnName("detected_at");
        builder.Property(a => a.AlertType).HasColumnName("alert_type")
            .HasConversion(
                v => AlertTypeToString(v),
                v => StringToAlertType(v));
        builder.Property(a => a.Severity).HasColumnName("severity")
            .HasConversion(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<AlertSeverity>(v, true));
        builder.Property(a => a.AnomalyScore).HasColumnName("anomaly_score");
        builder.Property(a => a.ObservedLp100).HasColumnName("observed_lp100");
        builder.Property(a => a.ExpectedLp100).HasColumnName("expected_lp100");
        builder.Property(a => a.ParkedDropL).HasColumnName("parked_drop_l");
        builder.Property(a => a.Status).HasColumnName("status")
            .HasConversion(
                v => AlertStatusToString(v),
                v => StringToAlertStatus(v));
        builder.Property(a => a.Note).HasColumnName("note");
        builder.Property(a => a.ModelVersion).HasColumnName("model_version");
        builder.Property(a => a.ReviewedBy).HasColumnName("reviewed_by");
        builder.Property(a => a.ReviewedAt).HasColumnName("reviewed_at");
        builder.Property(a => a.CreatedAt).HasColumnName("created_at");
    }

    private static string AlertTypeToString(AlertType v) => v switch
    {
        AlertType.PossibleFuelLoss => "possible_fuel_loss",
        AlertType.HighConsumption => "high_consumption",
        AlertType.DrivingBehavior => "driving_behavior",
        AlertType.SensorCheck => "sensor_check",
        _ => v.ToString().ToLowerInvariant(),
    };

    private static AlertType StringToAlertType(string v) => v.Replace("_", "").ToLowerInvariant() switch
    {
        "possiblefuelloss" => AlertType.PossibleFuelLoss,
        "highconsumption" => AlertType.HighConsumption,
        "drivingbehavior" => AlertType.DrivingBehavior,
        "sensorcheck" => AlertType.SensorCheck,
        _ => AlertType.HighConsumption,
    };

    private static string AlertStatusToString(AlertStatus v) => v switch
    {
        AlertStatus.UnderReview => "under_review",
        _ => v.ToString().ToLowerInvariant(),
    };

    private static AlertStatus StringToAlertStatus(string v) => v.Replace("_", "").ToLowerInvariant() switch
    {
        "underreview" => AlertStatus.UnderReview,
        "confirmed" => AlertStatus.Confirmed,
        "dismissed" => AlertStatus.Dismissed,
        _ => AlertStatus.New,
    };
}

public class VehicleIdMappingConfiguration : IEntityTypeConfiguration<VehicleIdMapping>
{
    public void Configure(EntityTypeBuilder<VehicleIdMapping> builder)
    {
        builder.ToTable("vehicle_id_mappings");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.DeviceVehicleId).HasColumnName("device_vehicle_id");
        builder.Property(m => m.TenantVehicleId).HasColumnName("tenant_vehicle_id");
        builder.Property(m => m.TenantId).HasColumnName("tenant_id");
        builder.Ignore(m => m.CreatedAt);
        builder.Ignore(m => m.UpdatedAt);
        builder.HasIndex(m => m.TenantVehicleId).IsUnique();
    }
}

public class MlInferenceLogConfiguration : IEntityTypeConfiguration<MlInferenceLog>
{
    public void Configure(EntityTypeBuilder<MlInferenceLog> builder)
    {
        builder.ToTable("ml_inference_log");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("id").ValueGeneratedOnAdd();
        builder.Property(l => l.ReadingId).HasColumnName("reading_id");
        builder.Property(l => l.TenantVehicleId).HasColumnName("tenant_vehicle_id");
        builder.Property(l => l.ModelVersion).HasColumnName("model_version");
        builder.Property(l => l.IsAnomaly).HasColumnName("is_anomaly");
        builder.Property(l => l.AlertType).HasColumnName("alert_type");
        builder.Property(l => l.Severity).HasColumnName("severity");
        builder.Property(l => l.AnomalyScore).HasColumnName("anomaly_score");
        builder.Property(l => l.ExpectedLp100).HasColumnName("expected_lp100");
        builder.Property(l => l.AlertWritten).HasColumnName("alert_written");
        builder.Property(l => l.InferredAt).HasColumnName("inferred_at");
        builder.Property(l => l.ErrorMessage).HasColumnName("error_message");

    }
}
