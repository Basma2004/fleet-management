namespace Fleet.GpsTrackingService.Domain.Entities;

public class GpsPing
{
    public DateTimeOffset Time { get; init; }
    public Guid VehicleId { get; init; }
    public Guid TenantId { get; init; }
    public double Lat { get; init; }
    public double Lon { get; init; }
    public float? SpeedKph { get; init; }
    public float? Heading { get; init; }
    public bool? Ignition { get; init; }
    public float? OdometerKm { get; init; }
    public Guid MessageId { get; init; }
}
