using Fleet.TripService.Application.Utils;
using FluentAssertions;

namespace TripService.UnitTests.Utils;

public class GeoUtilsTests
{
    [Fact]
    public void HaversineDistanceKm_NewYorkToLondon_MatchesExpected()
    {
        var km = GeoUtils.HaversineDistanceKm(40.7128, -74.0060, 51.5074, -0.1278);
        km.Should().BeApproximately(5570.0, 20.0);
    }

    [Fact]
    public void HaversineDistanceMeters_SamePoint_ReturnsZero()
    {
        GeoUtils.HaversineDistanceMeters(40.7128, -74.0060, 40.7128, -74.0060).Should().Be(0.0);
    }

    [Fact]
    public void HaversineDistanceMeters_SmallOffset_IsWithinExpectedMeters()
    {
        // 0.001 degrees of latitude is ~111.2 meters
        var meters = GeoUtils.HaversineDistanceMeters(40.7128, -74.0060, 40.7138, -74.0060);
        meters.Should().BeApproximately(111.2, 2.0);
    }
}
