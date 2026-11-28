using Fleet.Shared.Domain;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Events;
using Fleet.TripService.Domain.ValueObjects;

namespace Fleet.TripService.Domain.Entities;

public class Trip : AggregateRoot, IAuditableEntity
{
    public Guid TenantId { get; private set; }
    public TripType TripType { get; private set; } = TripType.Scheduled;
    public Location Origin { get; private set; } = null!;
    public Location Destination { get; private set; } = null!;
    public DateTimeOffset PlannedStart { get; private set; }
    public DateTimeOffset PlannedEnd { get; private set; }
    public DateTimeOffset? ActualStart { get; private set; }
    public DateTimeOffset? ActualEnd { get; private set; }
    public TripStatus Status { get; private set; }
    public Guid? DriverId { get; private set; }
    public Guid? VehicleId { get; private set; }
    public string? RequiredVehicleType { get; private set; }
    public decimal? DistanceKm { get; private set; }
    public int? DurationMinutes { get; private set; }
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }

    // Anti-split idle tracking fields
    public DateTimeOffset? StationarySince { get; private set; }
    public bool? LastIgnitionState { get; private set; }

    private Trip() { }

    public static Result<Trip> Create(
        Guid tenantId,
        Location origin,
        Location destination,
        DateTimeOffset plannedStart,
        DateTimeOffset plannedEnd,
        string? requiredVehicleType)
    {
        if (tenantId == Guid.Empty)
            return Result.Failure<Trip>("Tenant ID is required.");

        if (origin is null)
            return Result.Failure<Trip>("Origin location is required.");

        if (destination is null)
            return Result.Failure<Trip>("Destination location is required.");

        if (plannedEnd <= plannedStart)
            return Result.Failure<Trip>("Planned end must be after planned start.");

        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TripType = TripType.Scheduled,
            Origin = origin,
            Destination = destination,
            PlannedStart = plannedStart,
            PlannedEnd = plannedEnd,
            RequiredVehicleType = string.IsNullOrWhiteSpace(requiredVehicleType)
                ? null
                : requiredVehicleType.Trim(),
            Status = TripStatus.Planned,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        trip.AddDomainEvent(new TripCreatedDomainEvent(trip.Id, tenantId));
        return Result.Success(trip);
    }

    public static Trip CreateAutoRecorded(
        Guid tenantId,
        Guid vehicleId,
        Location origin,
        DateTimeOffset actualStart)
    {
        var trip = new Trip
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            TripType = TripType.AutoRecorded,
            VehicleId = vehicleId,
            Origin = origin,
            Destination = new Location(origin.Lat, origin.Lon, origin.Address),
            PlannedStart = actualStart,
            PlannedEnd = actualStart.AddHours(24),
            ActualStart = actualStart,
            Status = TripStatus.InProgress,
            CreatedBy = "system",
            UpdatedBy = "system",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        trip.AddDomainEvent(new TripCreatedDomainEvent(trip.Id, tenantId));
        trip.AddDomainEvent(new TripStartedDomainEvent(trip.Id, tenantId));
        return trip;
    }

    public Result AssignDriver(Guid driverId)
    {
        if (driverId == Guid.Empty)
            return Result.Failure("Driver ID is required.");

        if (Status != TripStatus.Planned && Status != TripStatus.Assigned)
            return Result.Failure("Can only assign driver to planned or assigned trips.");

        DriverId = driverId;
        if (VehicleId.HasValue)
            Status = TripStatus.Assigned;

        UpdatedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new DriverAssignedToTripDomainEvent(Id, driverId, TenantId));
        return Result.Success();
    }

    public Result AssignVehicle(Guid vehicleId)
    {
        if (vehicleId == Guid.Empty)
            return Result.Failure("Vehicle ID is required.");

        if (Status != TripStatus.Planned && Status != TripStatus.Assigned)
            return Result.Failure("Can only assign vehicle to planned or assigned trips.");

        VehicleId = vehicleId;
        if (DriverId.HasValue)
            Status = TripStatus.Assigned;

        UpdatedAt = DateTimeOffset.UtcNow;
        AddDomainEvent(new VehicleAssignedToTripDomainEvent(Id, vehicleId, TenantId));
        return Result.Success();
    }

    public Result StartTrip(DateTimeOffset? startedAt = null)
    {
        if (Status != TripStatus.Assigned)
            return Result.Failure("Trip must be assigned before starting.");

        if (!DriverId.HasValue || !VehicleId.HasValue)
            return Result.Failure("Both driver and vehicle must be assigned before starting.");

        Status = TripStatus.InProgress;
        ActualStart = startedAt ?? DateTimeOffset.UtcNow;
        StationarySince = null;
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new TripStartedDomainEvent(Id, TenantId));
        return Result.Success();
    }

    public Result CompleteTrip(decimal? distanceKm = null, DateTimeOffset? completedAt = null)
    {
        if (Status != TripStatus.InProgress)
            return Result.Failure("Only in-progress trips can be completed.");

        Status = TripStatus.Completed;
        ActualEnd = completedAt ?? DateTimeOffset.UtcNow;
        DistanceKm = distanceKm;
        DurationMinutes = Math.Max(0, (int)(ActualEnd.Value - ActualStart!.Value).TotalMinutes);
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new TripCompletedDomainEvent(
            Id, DriverId, VehicleId!.Value, TenantId, DistanceKm, DurationMinutes.Value));
        return Result.Success();
    }

    public Result CompleteAutoTrip(Location destination, decimal? distanceKm = null, DateTimeOffset? completedAt = null)
    {
        if (Status != TripStatus.InProgress)
            return Result.Failure("Only in-progress trips can be completed.");

        if (TripType != TripType.AutoRecorded)
            return Result.Failure("CompleteAutoTrip is only valid for auto-recorded trips.");

        Status = TripStatus.Completed;
        Destination = destination;
        ActualEnd = completedAt ?? DateTimeOffset.UtcNow;
        DistanceKm = distanceKm;
        DurationMinutes = Math.Max(0, (int)(ActualEnd.Value - ActualStart!.Value).TotalMinutes);
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new TripCompletedDomainEvent(
            Id, DriverId, VehicleId!.Value, TenantId, DistanceKm, DurationMinutes.Value));
        return Result.Success();
    }

    public Result CancelTrip(string? reason = null)
    {
        if (Status == TripStatus.Completed)
            return Result.Failure("Cannot cancel a completed trip.");

        if (Status == TripStatus.Cancelled)
            return Result.Failure("Trip is already cancelled.");

        Status = TripStatus.Cancelled;
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new TripCancelledDomainEvent(Id, TenantId, reason));
        return Result.Success();
    }

    public void UpdateMovementState(bool isMoving, bool? ignition, DateTimeOffset timestamp)
    {
        LastIgnitionState = ignition;

        if (isMoving)
        {
            StationarySince = null;
        }
        else if (!StationarySince.HasValue)
        {
            StationarySince = timestamp;
        }

        UpdatedAt = DateTimeOffset.UtcNow;
    }

    public void UpdateDestination(Location latestPosition)
    {
        if (TripType == TripType.AutoRecorded && Status == TripStatus.InProgress)
        {
            Destination = latestPosition;
            UpdatedAt = DateTimeOffset.UtcNow;
        }
    }

    public TimeSpan? StationaryDuration(DateTimeOffset now) =>
        StationarySince.HasValue ? now - StationarySince.Value : null;

    public bool OverlapsWith(DateTimeOffset start, DateTimeOffset end) =>
        PlannedStart < end && PlannedEnd > start;
}
