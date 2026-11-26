namespace Fleet.GpsTrackingService.Domain.Entities;

public class VehicleGeofenceState
{
    public Guid VehicleId { get; set; }
    public Guid GeofenceId { get; set; }
    public bool IsInside { get; set; }
    public DateTimeOffset LastChecked { get; set; }
}
