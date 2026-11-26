using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Events;
using Fleet.TripService.Domain.ValueObjects;
using FluentAssertions;

namespace TripService.UnitTests.Domain;

public class TripTests
{
    private static readonly Location Origin = new(40.7128, -74.0060, "Manhattan");
    private static readonly Location Dest = new(40.7580, -73.9855, "Midtown");

    [Fact]
    public void Create_ValidWindow_ReturnsScheduledPlannedTrip()
    {
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var result = Trip.Create(Guid.NewGuid(), Origin, Dest, start, start.AddHours(2), "Van");

        result.IsSuccess.Should().BeTrue();
        result.Value.TripType.Should().Be(TripType.Scheduled);
        result.Value.Status.Should().Be(TripStatus.Planned);
        result.Value.DomainEvents.Should().ContainSingle(e => e is TripCreatedDomainEvent);
    }

    [Fact]
    public void Create_EndBeforeOrEqualStart_ReturnsFailure()
    {
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var result = Trip.Create(Guid.NewGuid(), Origin, Dest, start, start, null);

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("after planned start");
    }

    [Fact]
    public void CreateAutoRecorded_InitializesInProgressWithBothEvents()
    {
        var now = DateTimeOffset.UtcNow;
        var vehicleId = Guid.NewGuid();
        var trip = Trip.CreateAutoRecorded(Guid.NewGuid(), vehicleId, Origin, now);

        trip.TripType.Should().Be(TripType.AutoRecorded);
        trip.Status.Should().Be(TripStatus.InProgress);
        trip.VehicleId.Should().Be(vehicleId);
        trip.ActualStart.Should().Be(now);
        trip.Destination.Should().Be(Origin);
        trip.DomainEvents.Should().Contain(e => e is TripCreatedDomainEvent);
        trip.DomainEvents.Should().Contain(e => e is TripStartedDomainEvent);
    }

    [Fact]
    public void Lifecycle_AssignBothThenStartThenComplete_Succeeds()
    {
        var start = DateTimeOffset.UtcNow.AddHours(1);
        var trip = Trip.Create(Guid.NewGuid(), Origin, Dest, start, start.AddHours(2), null).Value;

        trip.StartTrip().IsFailure.Should().BeTrue(); // cannot start before Assigned

        trip.AssignDriver(Guid.NewGuid()).IsSuccess.Should().BeTrue();
        trip.Status.Should().Be(TripStatus.Planned); // still missing vehicle

        trip.AssignVehicle(Guid.NewGuid()).IsSuccess.Should().BeTrue();
        trip.Status.Should().Be(TripStatus.Assigned);

        var t0 = DateTimeOffset.UtcNow;
        trip.StartTrip(t0).IsSuccess.Should().BeTrue();
        trip.Status.Should().Be(TripStatus.InProgress);

        trip.CompleteTrip(18.5m, t0.AddMinutes(42)).IsSuccess.Should().BeTrue();
        trip.Status.Should().Be(TripStatus.Completed);
        trip.DistanceKm.Should().Be(18.5m);
        trip.DurationMinutes.Should().Be(42);

        trip.CancelTrip("too late").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void CompleteAutoTrip_UpdatesDestinationAndDistance()
    {
        var t0 = DateTimeOffset.UtcNow.AddMinutes(-25);
        var trip = Trip.CreateAutoRecorded(Guid.NewGuid(), Guid.NewGuid(), Origin, t0);

        var res = trip.CompleteAutoTrip(Dest, 12.3m, t0.AddMinutes(25));

        res.IsSuccess.Should().BeTrue();
        trip.Status.Should().Be(TripStatus.Completed);
        trip.Destination.Should().Be(Dest);
        trip.DistanceKm.Should().Be(12.3m);
        trip.DurationMinutes.Should().Be(25);
    }

    [Fact]
    public void UpdateMovementState_TracksStationarySinceAndResetsOnMovement()
    {
        var t0 = DateTimeOffset.UtcNow;
        var trip = Trip.CreateAutoRecorded(Guid.NewGuid(), Guid.NewGuid(), Origin, t0);

        trip.UpdateMovementState(isMoving: false, ignition: false, t0.AddMinutes(5));
        trip.StationarySince.Should().Be(t0.AddMinutes(5));

        // Staying stopped preserves original StationarySince
        trip.UpdateMovementState(isMoving: false, ignition: false, t0.AddMinutes(8));
        trip.StationarySince.Should().Be(t0.AddMinutes(5));

        // Moving again resets StationarySince (anti-split)
        trip.UpdateMovementState(isMoving: true, ignition: true, t0.AddMinutes(9));
        trip.StationarySince.Should().BeNull();
    }

    [Fact]
    public void OverlapsWith_DetectsOverlapsAndIgnoresAdjacentWindows()
    {
        var start = DateTimeOffset.UtcNow;
        var trip = Trip.Create(Guid.NewGuid(), Origin, Dest, start, start.AddHours(2), null).Value;

        trip.OverlapsWith(start.AddHours(1), start.AddHours(3)).Should().BeTrue();
        trip.OverlapsWith(start.AddHours(2), start.AddHours(4)).Should().BeFalse();
        trip.OverlapsWith(start.AddHours(-2), start).Should().BeFalse();
    }
}
