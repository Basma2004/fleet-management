using Fleet.GpsTrackingService.Application.Services;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Models;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Domain;
using FluentAssertions;
using Moq;

namespace GpsTrackingService.UnitTests.Services;

public class TrackQueryValidationTests
{
    private readonly Mock<IGpsPingRepository> _pingRepo = new();
    private readonly Mock<IVehiclePositionRepository> _posRepo = new();
    private readonly GpsQueryService _sut;

    public TrackQueryValidationTests()
    {
        _sut = new GpsQueryService(_pingRepo.Object, _posRepo.Object);
    }

    [Fact]
    public async Task GetTrackAsync_RangeExceedsSevenDays_ReturnsFailure()
    {
        var from = DateTimeOffset.UtcNow.AddDays(-8);
        var to = DateTimeOffset.UtcNow;

        var result = await _sut.GetTrackAsync(Guid.NewGuid(), Guid.NewGuid(), from, to, new PaginationParams());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("7 days");
    }

    [Fact]
    public async Task GetTrackAsync_FromAfterTo_ReturnsFailure()
    {
        var from = DateTimeOffset.UtcNow;
        var to = from.AddHours(-1);

        var result = await _sut.GetTrackAsync(Guid.NewGuid(), Guid.NewGuid(), from, to, new PaginationParams());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("earlier");
    }

    [Fact]
    public async Task GetTrackAsync_ValidRange_ReturnsPagedTrackPoints()
    {
        var vehicleId = Guid.NewGuid();
        var tenantId = Guid.NewGuid();
        var from = DateTimeOffset.UtcNow.AddHours(-2);
        var to = DateTimeOffset.UtcNow;
        var pagination = new PaginationParams { Page = 1, PageSize = 10 };

        _pingRepo.Setup(r => r.GetTrackAsync(vehicleId, tenantId, from, to, pagination, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new GpsPing { Time = from.AddMinutes(10), VehicleId = vehicleId, TenantId = tenantId, Lat = 40.71, Lon = -74.00, SpeedKph = 40f, Heading = 90f, MessageId = Guid.NewGuid() }
            });
        _pingRepo.Setup(r => r.GetTrackCountAsync(vehicleId, tenantId, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(1);

        var result = await _sut.GetTrackAsync(vehicleId, tenantId, from, to, pagination);

        result.IsSuccess.Should().BeTrue();
        result.Value.TotalCount.Should().Be(1);
        result.Value.Items.Should().HaveCount(1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    [InlineData(50001)]
    public async Task GetNearbyVehiclesAsync_InvalidRadius_ReturnsFailure(double radiusMeters)
    {
        var result = await _sut.GetNearbyVehiclesAsync(40.71, -74.00, radiusMeters, Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("50000");
    }

    [Fact]
    public async Task GetLatestLocationAsync_NotFound_ReturnsFailure()
    {
        var vehicleId = Guid.NewGuid();
        _posRepo.Setup(r => r.GetLatestAsync(vehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((VehiclePosition?)null);

        var result = await _sut.GetLatestLocationAsync(vehicleId);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task GetLatestLocationAsync_ForDifferentTenant_ReturnsFailure()
    {
        var vehicleId = Guid.NewGuid();
        var otherTenantId = Guid.NewGuid();
        _posRepo.Setup(r => r.GetLatestForTenantAsync(vehicleId, otherTenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((VehiclePosition?)null);

        var result = await _sut.GetLatestLocationAsync(vehicleId, otherTenantId);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("not found");
    }

    [Fact]
    public async Task GetDistanceAsync_ValidRange_ReturnsDistanceAndMethod()
    {
        var vehicleId = Guid.NewGuid();
        var from = DateTimeOffset.UtcNow.AddHours(-1);
        var to = DateTimeOffset.UtcNow;

        _pingRepo.Setup(r => r.GetDistanceAsync(vehicleId, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DistanceCalculationResult(42.5m, "odometer"));

        var result = await _sut.GetDistanceAsync(vehicleId, from, to);

        result.IsSuccess.Should().BeTrue();
        result.Value.DistanceKm.Should().Be(42.5m);
        result.Value.Method.Should().Be("odometer");
    }

    [Fact]
    public async Task GetDistanceAsync_FromAfterTo_ReturnsFailure()
    {
        var now = DateTimeOffset.UtcNow;

        var result = await _sut.GetDistanceAsync(Guid.NewGuid(), now, now.AddMinutes(-5));

        result.IsFailure.Should().BeTrue();
    }
}
