namespace Fleet.TripService.Domain.ValueObjects;

public record Location(double Lat, double Lon, string? Address = null)
{
    private Location() : this(0, 0, null) { }
}
