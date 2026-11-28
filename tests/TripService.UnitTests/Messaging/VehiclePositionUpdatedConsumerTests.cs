using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.Configuration;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Domain.ValueObjects;
using Fleet.TripService.Infrastructure.Messaging;
using FluentAssertions;
using MassTransit;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace TripService.UnitTests.Messaging;

public class VehiclePositionUpdatedConsumerTests
{
    private readonly Mock<ITripRepository> _tripRepo = new();
    private readonly Mock<IGpsServiceClient> _gpsClient = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly TripLifecycleOptions _options = new();
    private readonly VehiclePositionUpdatedConsumer _sut;

    public VehiclePositionUpdatedConsumerTests()
    {
        _sut = new VehiclePositionUpdatedConsumer(
            _tripRepo.Object,
            _gpsClient.Object,
            _eventPublisher.Object,
            Options.Create(_options),
            NullLogger<VehiclePositionUpdatedConsumer>.Instance);
    }

    private static ConsumeContext<VehiclePositionUpdated> Wrap(VehiclePositionUpdated msg)
    {
        var ctx = new Mock<ConsumeContext<VehiclePositionUpdated>>();
        ctx.SetupGet(c => c.Message).Returns(msg);
        ctx.SetupGet(c => c.CancellationToken).Returns(CancellationToken.None);
        return ctx.Object;
    }

    [Fact]
    public async Task MovingVehicle_WithAssignedScheduledTripInGraceWindow_AutoStartsTrip()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        var assigned = Trip.Create(
            tenantId,
            new Location(40.71, -74.00),
            new Location(40.75, -73.98),
            now.AddMinutes(5),
            now.AddHours(1),
            null).Value;
        assigned.AssignDriver(Guid.NewGuid());
        assigned.AssignVehicle(vehicleId);

        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Trip?)null);
        _tripRepo.Setup(r => r.GetNextAssignedTripForVehicleAsync(vehicleId, tenantId, now, _options.ScheduledStartGraceWindow, It.IsAny<CancellationToken>()))
            .ReturnsAsync(assigned);

        var ping = new VehiclePositionUpdated(vehicleId, tenantId, 40.71, -74.00, 35.0, 90.0, true, 1000f, now);
        await _sut.Consume(Wrap(ping));

        assigned.Status.Should().Be(TripStatus.InProgress);
        assigned.ActualStart.Should().Be(now);
        _tripRepo.Verify(r => r.UpdateAsync(assigned, It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.Is<TripStarted>(e => e.TripId == assigned.Id), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ScheduledTrip_ShortStopThreeMinutes_DoesNotSplitOrComplete()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-20);

        var trip = Trip.Create(tenantId, new Location(40.71, -74.00), new Location(40.75, -73.98), t0, t0.AddHours(1), null).Value;
        trip.AssignDriver(Guid.NewGuid());
        trip.AssignVehicle(vehicleId);
        trip.StartTrip(t0);

        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trip);

        // Even right at destination, 3 minutes stopped is below the 5-minute ignition-off threshold
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.75, -73.98, 0.0, 0.0, false, 1010f, t0.AddMinutes(10))));
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.75, -73.98, 0.0, 0.0, false, 1010f, t0.AddMinutes(13))));

        trip.Status.Should().Be(TripStatus.InProgress);
        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<TripCompleted>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScheduledTrip_StoppedTenMinutesFarFromDestination_DoesNotComplete()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-30);

        var trip = Trip.Create(tenantId, new Location(40.71, -74.00), new Location(40.80, -73.95), t0, t0.AddHours(1), null).Value;
        trip.AssignDriver(Guid.NewGuid());
        trip.AssignVehicle(vehicleId);
        trip.StartTrip(t0);

        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trip);

        // Stopped mid-route (~5 km away from destination) for 10 min -> must NOT complete
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.74, -73.98, 0.0, 0.0, false, 1005f, t0.AddMinutes(10))));
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.74, -73.98, 0.0, 0.0, false, 1005f, t0.AddMinutes(20))));

        trip.Status.Should().Be(TripStatus.InProgress);
        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<TripCompleted>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ScheduledTrip_WithinArrivalRadiusAndIgnitionOffFiveMinutes_AutoCompletesWithDistance()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-30);

        var trip = Trip.Create(tenantId, new Location(40.71, -74.00), new Location(40.75, -73.98), t0, t0.AddHours(1), null).Value;
        trip.AssignDriver(Guid.NewGuid());
        trip.AssignVehicle(vehicleId);
        trip.StartTrip(t0);

        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(trip);
        _gpsClient.Setup(g => g.GetDistanceAsync(vehicleId, t0, t0.AddMinutes(25), It.IsAny<CancellationToken>()))
            .ReturnsAsync(14.7m);

        // Arrive at destination (0 m away), stop at +20m, still stopped at +25m (5 min) with Ignition = false
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.75, -73.98, 0.0, 0.0, false, 1015f, t0.AddMinutes(20))));
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.75, -73.98, 0.0, 0.0, false, 1015f, t0.AddMinutes(25))));

        trip.Status.Should().Be(TripStatus.Completed);
        trip.DistanceKm.Should().Be(14.7m);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.Is<TripCompleted>(e => e.TripId == trip.Id && e.DistanceKm == 14.7m),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task MovingVehicle_WithNoActiveOrAssignedTrip_CreatesAutoRecordedTrip()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var now = DateTimeOffset.UtcNow;

        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Trip?)null);
        _tripRepo.Setup(r => r.GetNextAssignedTripForVehicleAsync(vehicleId, tenantId, now, _options.ScheduledStartGraceWindow, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Trip?)null);

        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.71, -74.00, 42.0, 180.0, true, 5000f, now)));

        _tripRepo.Verify(r => r.AddAsync(
            It.Is<Trip>(t => t.TripType == TripType.AutoRecorded && t.Status == TripStatus.InProgress && t.VehicleId == vehicleId),
            It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.Is<TripStarted>(e => e.TripType == "AutoRecorded" && e.VehicleId == vehicleId),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task AutoRecordedTrip_IgnitionOffFifteenMinutes_Completes_WhileIgnitionOnRequiresThirtyMinutes()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-45);

        var autoTrip = Trip.CreateAutoRecorded(tenantId, vehicleId, new Location(40.71, -74.00), t0);
        _tripRepo.Setup(r => r.GetActiveTripForVehicleAsync(vehicleId, tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(autoTrip);
        _gpsClient.Setup(g => g.GetDistanceAsync(vehicleId, t0, It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(22.4m);

        // Stop at +10 min with Ignition ON
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.76, -73.97, 0.0, 0.0, true, 5022f, t0.AddMinutes(10))));
        // At +25 min (15 min stopped, Ignition ON) -> must NOT complete (needs 30 min when idling!)
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.76, -73.97, 0.0, 0.0, true, 5022f, t0.AddMinutes(25))));
        autoTrip.Status.Should().Be(TripStatus.InProgress);

        // Turn Ignition OFF at +26 min (16 min stopped total, >= 15 min Ignition OFF threshold) -> completes!
        await _sut.Consume(Wrap(new VehiclePositionUpdated(vehicleId, tenantId, 40.76, -73.97, 0.0, 0.0, false, 5022f, t0.AddMinutes(26))));

        autoTrip.Status.Should().Be(TripStatus.Completed);
        autoTrip.DistanceKm.Should().Be(22.4m);
        autoTrip.Destination.Lat.Should().Be(40.76);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.Is<TripCompleted>(e => e.TripId == autoTrip.Id && e.TripType == "AutoRecorded" && e.DistanceKm == 22.4m),
            It.IsAny<CancellationToken>()), Times.Once);
    }
}
