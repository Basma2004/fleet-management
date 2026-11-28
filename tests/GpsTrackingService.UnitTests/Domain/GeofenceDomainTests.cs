using Fleet.GpsTrackingService.Domain.Entities;
using FluentAssertions;
using NetTopologySuite.Geometries;

namespace GpsTrackingService.UnitTests.Domain;

public class GeofenceDomainTests
{
    private static readonly GeometryFactory Factory = new(new PrecisionModel(), 4326);

    private static Polygon CreateValidSquare() => Factory.CreatePolygon(
    [
        new Coordinate(-74.01, 40.70),
        new Coordinate(-74.00, 40.70),
        new Coordinate(-74.00, 40.72),
        new Coordinate(-74.01, 40.72),
        new Coordinate(-74.01, 40.70)
    ]);

    [Fact]
    public void Create_WithValidPolygon_SucceedsAndSetsWgs84Srid()
    {
        var tenantId = Guid.NewGuid();
        var polygon = CreateValidSquare();
        polygon.SRID = 0;

        var result = Geofence.Create(tenantId, "Downtown Depot", polygon);

        result.IsSuccess.Should().BeTrue();
        result.Value.Name.Should().Be("Downtown Depot");
        result.Value.Active.Should().BeTrue();
        result.Value.Boundary.SRID.Should().Be(4326);
    }

    [Fact]
    public void Create_WithNonPolygonGeometry_ReturnsFailure()
    {
        var point = Factory.CreatePoint(new Coordinate(-74.005, 40.71));

        var result = Geofence.Create(Guid.NewGuid(), "Invalid Zone", point);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("valid polygon");
    }

    [Fact]
    public void Create_WithEmptyName_ReturnsFailure()
    {
        var result = Geofence.Create(Guid.NewGuid(), "   ", CreateValidSquare());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("name");
    }

    [Fact]
    public void Contains_PointInsidePolygon_ReturnsTrue_AndOutsideReturnsFalse()
    {
        var geofence = Geofence.Create(Guid.NewGuid(), "Depot", CreateValidSquare()).Value;

        geofence.Contains(40.71, -74.005).Should().BeTrue();
        geofence.Contains(40.80, -74.005).Should().BeFalse();
    }

    [Fact]
    public void Deactivate_Twice_FailsOnSecondCall()
    {
        var geofence = Geofence.Create(Guid.NewGuid(), "Depot", CreateValidSquare()).Value;

        geofence.Deactivate().IsSuccess.Should().BeTrue();
        geofence.Active.Should().BeFalse();

        var second = geofence.Deactivate();
        second.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void VehiclePosition_IsStale_ReflectsFiveMinuteThreshold()
    {
        var fresh = VehiclePosition.Create(
            Guid.NewGuid(), Guid.NewGuid(), 40.71, -74.00, 30f, 90f, true, DateTimeOffset.UtcNow.AddMinutes(-1));
        var stale = VehiclePosition.Create(
            Guid.NewGuid(), Guid.NewGuid(), 40.71, -74.00, 0f, 0f, false, DateTimeOffset.UtcNow.AddMinutes(-10));

        fresh.IsStale.Should().BeFalse();
        stale.IsStale.Should().BeTrue();
    }
}
