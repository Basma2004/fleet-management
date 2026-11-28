namespace Fleet.FuelService.Application.Interfaces;

/// <summary>
/// DTOs used in the Application layer (not EF entities).
/// </summary>
public record ObdReadingDto(
    int ReadingId,
    Guid TenantVehicleId,
    int DeviceVehicleId,
    Guid TenantId,
    DateTimeOffset Ts,
    double DistanceKm,
    double AvgSpeed,
    double IdleRatio,
    double LoadFactor,
    double AmbientTemp,
    int HarshEvents,
    double Lp100,
    double ParkedDropL,
    double FuelUsedL);

public record FuelServiceConfig(
    bool MlEnabled,
    bool MlWriteAlerts,
    int AlertCooldownHours,
    double PossibleFuelLossThresholdL,
    double HighConsumptionMultiplier,
    double SensorCheckMultiplier,
    int DrivingBehaviorHarshEventsThreshold);

public static class FuelServiceConfigDefaults
{
    public static FuelServiceConfig Default => new(
        MlEnabled: true,
        MlWriteAlerts: false,  // shadow mode
        AlertCooldownHours: 4,
        PossibleFuelLossThresholdL: 5.0,
        HighConsumptionMultiplier: 1.5,
        SensorCheckMultiplier: 2.0,
        DrivingBehaviorHarshEventsThreshold: 6);
}
