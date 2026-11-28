using Fleet.Shared.Messaging;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.Services;
using Fleet.TripService.Application.Validators;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Domain.ValueObjects;
using FluentAssertions;
using Moq;

namespace TripService.UnitTests.Services;

public class DriverSuggestionTests
{
    [Fact]
    public async Task SuggestDriversAsync_RanksCloseLowWorkloadFirst_AndExcludesOverlappingDriver()
    {
        var tenantId = Guid.NewGuid();
        var start = DateTimeOffset.UtcNow.AddHours(2);
        var trip = Trip.Create(
            tenantId,
            new Location(40.7128, -74.0060, "Origin"),
            new Location(40.7580, -73.9855, "Dest"),
            start,
            start.AddHours(2),
            null).Value;

        var driverA = Guid.NewGuid(); // Close + 0 trips -> #1
        var driverB = Guid.NewGuid(); // Far   + 0 trips -> #2
        var driverC = Guid.NewGuid(); // Close + 9 trips -> #3
        var driverD = Guid.NewGuid(); // Overlapping trip -> excluded

        var vehA = Guid.NewGuid();
        var vehB = Guid.NewGuid();
        var vehC = Guid.NewGuid();

        var tripRepo = new Mock<ITripRepository>();
        var driverClient = new Mock<IDriverServiceClient>();
        var vehicleClient = new Mock<IVehicleServiceClient>();
        var gpsClient = new Mock<IGpsServiceClient>();
        var eventPublisher = new Mock<IEventPublisher>();

        tripRepo.Setup(r => r.GetByIdAsync(trip.Id, tenantId, It.IsAny<CancellationToken>())).ReturnsAsync(trip);

        driverClient.Setup(c => c.GetAvailableDriversAsync(tenantId, trip.PlannedStart, trip.PlannedEnd, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new AvailableDriverInfo(driverA, "Alice Close", "Available"),
                new AvailableDriverInfo(driverB, "Bob Far", "Available"),
                new AvailableDriverInfo(driverC, "Charlie Busy", "Available"),
                new AvailableDriverInfo(driverD, "Dan Conflict", "Available")
            });

        // No overlaps for A, B, C; overlap for D
        tripRepo.Setup(r => r.GetOverlappingTripsForDriverAsync(It.IsAny<Guid>(), trip.PlannedStart, trip.PlannedEnd, trip.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Trip>());
        tripRepo.Setup(r => r.GetOverlappingTripsForDriverAsync(driverD, trip.PlannedStart, trip.PlannedEnd, trip.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { trip });

        // Last completed trips for vehicle lookup
        tripRepo.Setup(r => r.GetLastCompletedTripForDriverAsync(driverA, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Trip.CreateAutoRecorded(tenantId, vehA, new Location(40.713, -74.006), start.AddHours(-3)));
        tripRepo.Setup(r => r.GetLastCompletedTripForDriverAsync(driverB, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Trip.CreateAutoRecorded(tenantId, vehB, new Location(41.500, -74.006), start.AddHours(-3)));
        tripRepo.Setup(r => r.GetLastCompletedTripForDriverAsync(driverC, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Trip.CreateAutoRecorded(tenantId, vehC, new Location(40.713, -74.006), start.AddHours(-3)));

        gpsClient.Setup(g => g.GetVehiclePositionAsync(vehA, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VehiclePositionInfo(40.7130, -74.0060, DateTimeOffset.UtcNow, false));
        gpsClient.Setup(g => g.GetVehiclePositionAsync(vehB, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VehiclePositionInfo(41.5000, -74.0060, DateTimeOffset.UtcNow, false)); // ~87 km away
        gpsClient.Setup(g => g.GetVehiclePositionAsync(vehC, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new VehiclePositionInfo(40.7130, -74.0060, DateTimeOffset.UtcNow, false));

        tripRepo.Setup(r => r.GetCompletedTripCountForDriverAsync(driverA, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        tripRepo.Setup(r => r.GetCompletedTripCountForDriverAsync(driverB, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(0);
        tripRepo.Setup(r => r.GetCompletedTripCountForDriverAsync(driverC, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>())).ReturnsAsync(9);

        var sut = new TripAppService(
            tripRepo.Object, driverClient.Object, vehicleClient.Object,
            gpsClient.Object, eventPublisher.Object, new CreateTripRequestValidator());

        var result = await sut.SuggestDriversAsync(trip.Id, tenantId);

        result.IsSuccess.Should().BeTrue();
        result.Value.Should().HaveCount(3);
        result.Value.Select(s => s.DriverId).Should().NotContain(driverD);
        result.Value[0].DriverId.Should().Be(driverA);
    }
}
