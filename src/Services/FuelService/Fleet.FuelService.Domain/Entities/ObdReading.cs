using Fleet.FuelService.Domain.Enums;
using Fleet.Shared.Domain;

namespace Fleet.FuelService.Domain.Entities;

/// <summary>
/// OBD-II reading ingested from MQTT or batch REST endpoint.
/// </summary>
public class ObdReading : AggregateRoot
{
    public int ReadingId { get; private set; }
    public Guid TenantVehicleId { get; private set; }
    public int DeviceVehicleId { get; private set; }
    public Guid TenantId { get; private set; }
    public DateTimeOffset Ts { get; private set; }
    public double DistanceKm { get; private set; }
    public double AvgSpeed { get; private set; }
    public double IdleRatio { get; private set; }
    public double LoadFactor { get; private set; }
    public double AmbientTemp { get; private set; }
    public int HarshEvents { get; private set; }
    public double Lp100 { get; private set; }
    public double ParkedDropL { get; private set; }
    public double FuelUsedL { get; private set; }
    public bool IsProcessed { get; private set; }
    public DateTimeOffset IngestedAt { get; private set; }

    private ObdReading() { }

    public static ObdReading Create(
        int readingId, Guid tenantVehicleId, int deviceVehicleId, Guid tenantId,
        DateTimeOffset ts, double distanceKm, double avgSpeed, double idleRatio,
        double loadFactor, double ambientTemp, int harshEvents, double lp100,
        double parkedDropL, double fuelUsedL)
    {
        return new ObdReading
        {
            ReadingId = readingId,
            TenantVehicleId = tenantVehicleId,
            DeviceVehicleId = deviceVehicleId,
            TenantId = tenantId,
            Ts = ts,
            DistanceKm = distanceKm,
            AvgSpeed = avgSpeed,
            IdleRatio = idleRatio,
            LoadFactor = loadFactor,
            AmbientTemp = ambientTemp,
            HarshEvents = harshEvents,
            Lp100 = lp100,
            ParkedDropL = parkedDropL,
            FuelUsedL = fuelUsedL,
            IsProcessed = false,
            IngestedAt = DateTimeOffset.UtcNow,
        };
    }

    public void MarkProcessed() => IsProcessed = true;
}
