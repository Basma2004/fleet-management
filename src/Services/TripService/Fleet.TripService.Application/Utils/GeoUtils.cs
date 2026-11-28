namespace Fleet.TripService.Application.Utils;

public static class GeoUtils
{
    private const double EarthRadiusKm = 6371.0;

    public static double HaversineDistanceKm(double lat1, double lon1, double lat2, double lon2)
    {
        var dLat = ToRadians(lat2 - lat1);
        var dLon = ToRadians(lon2 - lon1);
        var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                Math.Cos(ToRadians(lat1)) * Math.Cos(ToRadians(lat2)) *
                Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        return EarthRadiusKm * c;
    }

    public static double HaversineDistanceMeters(double lat1, double lon1, double lat2, double lon2)
        => HaversineDistanceKm(lat1, lon1, lat2, lon2) * 1000.0;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180.0;
}
