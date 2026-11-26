using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Application.Services;
using Fleet.TripService.Application.Validators;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Domain.ValueObjects;
using FluentAssertions;
using Moq;

namespace TripService.UnitTests.Services;

public class TripAppServiceTests
{
    private readonly Mock<ITripRepository> _tripRepo = new();
    private readonly Mock<IDriverServiceClient> _driverClient = new();
    private readonly Mock<IVehicleServiceClient> _vehicleClient = new();
    private readonly Mock<IGpsServiceClient> _gpsClient = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly TripAppService _sut;

    public TripAppServiceTests()
    {
        _sut = new TripAppService(
            _tripRepo.Object,
            _driverClient.Object,
            _vehicleClient.Object,
            _gpsClient.Object,
            _eventPublisher.Object,
            new CreateTripRequestValidator());
    }

    private static Trip CreatePlannedTrip(Guid tenantId, string? requiredType = null)
    {
        var start = DateTimeOffset.UtcNow.AddHours(1);
        return Trip.Create(
            tenantId,
            new Location(40.71, -74.00, "A"),
            new Location(40.75, -73.98, "B"),
            start,
            start.AddHours(2),
            requiredType).Value;
    }

    [Fact]
    public async Task AssignDriverAsync_AvailableAndNoOverlap_SucceedsAndPublishesEvent()
    {
        var tenantId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var trip = CreatePlannedTrip(tenantId);

        _tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        _driverClient.Setup(c => c.GetDriverAvailabilityAsync(driverId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverAvailabilityInfo(true, true, "Available"));
        _tripRepo.Setup(r => r.GetOverlappingTripsForDriverAsync(driverId, trip.PlannedStart, trip.PlannedEnd, trip.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Trip>());

        var result = await _sut.AssignDriverAsync(trip.Id, tenantId, new AssignDriverRequest(driverId), "admin");

        result.IsSuccess.Should().BeTrue();
        result.Value.DriverId.Should().Be(driverId);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.Is<DriverAssignedToTrip>(e => e.TripId == trip.Id && e.DriverId == driverId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AssignDriverAsync_UnavailableDriver_ReturnsConflictFailure()
    {
        var tenantId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var trip = CreatePlannedTrip(tenantId);

        _tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        _driverClient.Setup(c => c.GetDriverAvailabilityAsync(driverId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverAvailabilityInfo(false, true, "OnTrip"));

        var result = await _sut.AssignDriverAsync(trip.Id, tenantId, new AssignDriverRequest(driverId), "admin");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Conflict");
    }

    [Fact]
    public async Task AssignDriverAsync_OverlappingTrip_ReturnsConflictFailure()
    {
        var tenantId = Guid.NewGuid();
        var driverId = Guid.NewGuid();
        var trip = CreatePlannedTrip(tenantId);
        var conflicting = CreatePlannedTrip(tenantId);

        _tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        _driverClient.Setup(c => c.GetDriverAvailabilityAsync(driverId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new DriverAvailabilityInfo(true, true, "Available"));
        _tripRepo.Setup(r => r.GetOverlappingTripsForDriverAsync(driverId, trip.PlannedStart, trip.PlannedEnd, trip.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { conflicting });

        var result = await _sut.AssignDriverAsync(trip.Id, tenantId, new AssignDriverRequest(driverId), "admin");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("overlapping");
    }

    [Fact]
    public async Task AssignVehicleAsync_InMaintenance_ReturnsConflictFailure()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var trip = CreatePlannedTrip(tenantId);

        _tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        _vehicleClient.Setup(c => c.GetVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VehicleInfo(vehicleId, "Maintenance", "Van", "DEV-1"));

        var result = await _sut.AssignVehicleAsync(trip.Id, tenantId, new AssignVehicleRequest(vehicleId), "admin");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Conflict");
    }

    [Fact]
    public async Task AssignVehicleAsync_WrongRequiredType_ReturnsConflictFailure()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var trip = CreatePlannedTrip(tenantId, requiredType: "Truck");

        _tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);
        _vehicleClient.Setup(c => c.GetVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VehicleInfo(vehicleId, "Active", "Sedan", "DEV-1"));

        var result = await _sut.AssignVehicleAsync(trip.Id, tenantId, new AssignVehicleRequest(vehicleId), "admin");

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("does not match required type");
    }
}
