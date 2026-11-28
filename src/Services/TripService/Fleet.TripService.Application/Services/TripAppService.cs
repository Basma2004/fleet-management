using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Domain;
using Fleet.Shared.Messaging;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Application.Utils;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Models;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Domain.ValueObjects;
using FluentValidation;

namespace Fleet.TripService.Application.Services;

public class TripAppService : ITripAppService
{
    private readonly ITripRepository _tripRepo;
    private readonly IDriverServiceClient _driverClient;
    private readonly IVehicleServiceClient _vehicleClient;
    private readonly IGpsServiceClient _gpsClient;
    private readonly IEventPublisher _eventPublisher;
    private readonly IValidator<CreateTripRequest> _createValidator;

    public TripAppService(
        ITripRepository tripRepo,
        IDriverServiceClient driverClient,
        IVehicleServiceClient vehicleClient,
        IGpsServiceClient gpsClient,
        IEventPublisher eventPublisher,
        IValidator<CreateTripRequest> createValidator)
    {
        _tripRepo = tripRepo;
        _driverClient = driverClient;
        _vehicleClient = vehicleClient;
        _gpsClient = gpsClient;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
    }

    public async Task<Result<TripResponse>> CreateAsync(
        Guid tenantId,
        CreateTripRequest request,
        string actorId,
        CancellationToken ct = default)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Result.Failure<TripResponse>(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var origin = new Location(request.Origin.Lat, request.Origin.Lon, request.Origin.Address);
        var destination = new Location(request.Destination.Lat, request.Destination.Lon, request.Destination.Address);

        var tripResult = Trip.Create(
            tenantId,
            origin,
            destination,
            request.PlannedStart,
            request.PlannedEnd,
            request.RequiredVehicleType);

        if (!tripResult.IsSuccess)
            return Result.Failure<TripResponse>(tripResult.Error!);

        var trip = tripResult.Value;
        trip.CreatedBy = actorId;
        trip.UpdatedBy = actorId;

        await _tripRepo.AddAsync(trip, ct);
        await PublishAuditAsync(actorId, "create", trip.Id, tenantId, ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<TripResponse>> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<PagedResult<TripResponse>>> GetAllAsync(
        Guid tenantId,
        TripFilter filter,
        PaginationParams pagination,
        CancellationToken ct = default)
    {
        var paged = await _tripRepo.GetAllAsync(tenantId, filter, pagination, ct);
        var items = paged.Items.Select(MapToResponse).ToList();

        return Result.Success(new PagedResult<TripResponse>(
            items, paged.TotalCount, paged.Page, paged.PageSize));
    }

    public async Task<Result<TripResponse>> AssignDriverAsync(
        Guid id,
        Guid tenantId,
        AssignDriverRequest request,
        string actorId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        var availability = await _driverClient.GetDriverAvailabilityAsync(request.DriverId, tenantId, ct);
        if (availability is null)
            return Result.Failure<TripResponse>("Driver not found.");

        if (!availability.IsLicenseValid)
            return Result.Failure<TripResponse>("Conflict: driver license is expired.");

        if (!availability.IsAvailable)
            return Result.Failure<TripResponse>(
                $"Conflict: driver is not available (current status: {availability.Status}).");

        var overlaps = await _tripRepo.GetOverlappingTripsForDriverAsync(
            request.DriverId, trip.PlannedStart, trip.PlannedEnd, trip.Id, ct);
        if (overlaps.Count > 0)
            return Result.Failure<TripResponse>(
                $"Conflict: driver has {overlaps.Count} overlapping trip(s) in the planned time window.");

        var assignResult = trip.AssignDriver(request.DriverId);
        if (!assignResult.IsSuccess)
            return Result.Failure<TripResponse>(assignResult.Error!);

        trip.UpdatedBy = actorId;
        await _tripRepo.UpdateAsync(trip, ct);

        await PublishAuditAsync(actorId, "assign_driver", trip.Id, tenantId, ct);
        await _eventPublisher.PublishAsync(
            new DriverAssignedToTrip(trip.Id, request.DriverId, tenantId, DateTimeOffset.UtcNow), ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<TripResponse>> AssignVehicleAsync(
        Guid id,
        Guid tenantId,
        AssignVehicleRequest request,
        string actorId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        var vehicle = await _vehicleClient.GetVehicleAsync(request.VehicleId, tenantId, ct);
        if (vehicle is null)
            return Result.Failure<TripResponse>("Conflict: vehicle not found.");

        if (!string.Equals(vehicle.Status, "Active", StringComparison.OrdinalIgnoreCase))
            return Result.Failure<TripResponse>(
                $"Conflict: vehicle is not active (current status: {vehicle.Status}).");

        if (!string.IsNullOrWhiteSpace(trip.RequiredVehicleType) &&
            !string.Equals(vehicle.Type, trip.RequiredVehicleType, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<TripResponse>(
                $"Conflict: vehicle type '{vehicle.Type}' does not match required type '{trip.RequiredVehicleType}'.");
        }

        var overlaps = await _tripRepo.GetOverlappingTripsForVehicleAsync(
            request.VehicleId, trip.PlannedStart, trip.PlannedEnd, trip.Id, ct);
        if (overlaps.Count > 0)
            return Result.Failure<TripResponse>(
                $"Conflict: vehicle has {overlaps.Count} overlapping trip(s) in the planned time window.");

        var assignResult = trip.AssignVehicle(request.VehicleId);
        if (!assignResult.IsSuccess)
            return Result.Failure<TripResponse>(assignResult.Error!);

        trip.UpdatedBy = actorId;
        await _tripRepo.UpdateAsync(trip, ct);

        await PublishAuditAsync(actorId, "assign_vehicle", trip.Id, tenantId, ct);
        await _eventPublisher.PublishAsync(
            new VehicleAssignedToTrip(trip.Id, request.VehicleId, tenantId, DateTimeOffset.UtcNow), ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<TripResponse>> StartAsync(
        Guid id,
        Guid tenantId,
        string actorId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        var startResult = trip.StartTrip();
        if (!startResult.IsSuccess)
            return Result.Failure<TripResponse>(startResult.Error!);

        trip.UpdatedBy = actorId;
        await _tripRepo.UpdateAsync(trip, ct);

        await PublishAuditAsync(actorId, "start", trip.Id, tenantId, ct);
        await _eventPublisher.PublishAsync(new TripStarted(
            trip.Id,
            tenantId,
            trip.DriverId,
            trip.VehicleId!.Value,
            trip.TripType.ToString(),
            trip.ActualStart!.Value), ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<TripResponse>> CompleteAsync(
        Guid id,
        Guid tenantId,
        CompleteTripRequest? request,
        string actorId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        var completedAt = DateTimeOffset.UtcNow;
        var distanceKm = request?.DistanceKm;

        if (!distanceKm.HasValue && trip.VehicleId.HasValue && trip.ActualStart.HasValue)
        {
            distanceKm = await _gpsClient.GetDistanceAsync(
                trip.VehicleId.Value, trip.ActualStart.Value, completedAt, ct);
        }

        var completeResult = trip.CompleteTrip(distanceKm, completedAt);
        if (!completeResult.IsSuccess)
            return Result.Failure<TripResponse>(completeResult.Error!);

        trip.UpdatedBy = actorId;
        await _tripRepo.UpdateAsync(trip, ct);

        await PublishAuditAsync(actorId, "complete", trip.Id, tenantId, ct);
        await _eventPublisher.PublishAsync(new TripCompleted(
            trip.Id,
            tenantId,
            trip.DriverId,
            trip.VehicleId!.Value,
            trip.TripType.ToString(),
            trip.DistanceKm,
            trip.DurationMinutes!.Value,
            trip.ActualEnd!.Value), ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<TripResponse>> CancelAsync(
        Guid id,
        Guid tenantId,
        CancelTripRequest? request,
        string actorId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(id, tenantId, ct);
        if (trip is null)
            return Result.Failure<TripResponse>("Trip not found.");

        var cancelResult = trip.CancelTrip(request?.Reason);
        if (!cancelResult.IsSuccess)
            return Result.Failure<TripResponse>(cancelResult.Error!);

        trip.UpdatedBy = actorId;
        await _tripRepo.UpdateAsync(trip, ct);

        await PublishAuditAsync(actorId, "cancel", trip.Id, tenantId, ct);
        await _eventPublisher.PublishAsync(new TripCancelled(
            trip.Id,
            tenantId,
            trip.DriverId,
            trip.VehicleId,
            request?.Reason,
            DateTimeOffset.UtcNow), ct);

        return Result.Success(MapToResponse(trip));
    }

    public async Task<Result<IReadOnlyList<DriverSuggestionResponse>>> SuggestDriversAsync(
        Guid tripId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        var trip = await _tripRepo.GetByIdAsync(tripId, tenantId, ct);
        if (trip is null)
            return Result.Failure<IReadOnlyList<DriverSuggestionResponse>>("Trip not found.");

        var availableDrivers = await _driverClient.GetAvailableDriversAsync(
            tenantId, trip.PlannedStart, trip.PlannedEnd, ct);

        var suggestions = new List<DriverSuggestionResponse>();
        var since = DateTimeOffset.UtcNow.AddHours(-24);

        foreach (var driver in availableDrivers)
        {
            var overlaps = await _tripRepo.GetOverlappingTripsForDriverAsync(
                driver.Id, trip.PlannedStart, trip.PlannedEnd, trip.Id, ct);
            if (overlaps.Count > 0)
                continue;

            var reasons = new List<string>();
            double? distanceKm = null;

            var lastTrip = await _tripRepo.GetLastCompletedTripForDriverAsync(driver.Id, tenantId, ct);
            if (lastTrip?.VehicleId is Guid lastVehicleId)
            {
                var pos = await _gpsClient.GetVehiclePositionAsync(lastVehicleId, ct);
                if (pos is not null)
                {
                    distanceKm = Math.Round(GeoUtils.HaversineDistanceKm(
                        pos.Lat, pos.Lon, trip.Origin.Lat, trip.Origin.Lon), 2);
                    reasons.Add($"Distance to origin: {distanceKm:F1} km");
                }
            }

            if (!distanceKm.HasValue)
                reasons.Add("Last known GPS position unavailable (neutral proximity score)");

            var recentCount = await _tripRepo.GetCompletedTripCountForDriverAsync(driver.Id, since, ct);
            reasons.Add($"Completed trips (24h): {recentCount}");

            // Normalize: distance (0..100 km -> 0..50 pts, unknown -> 25 pts) + workload (0..10 trips -> 0..50 pts)
            var distancePenalty = distanceKm.HasValue ? Math.Min(distanceKm.Value / 2.0, 50.0) : 25.0;
            var workloadPenalty = Math.Min(recentCount * 5.0, 50.0);
            var score = Math.Round(100.0 - distancePenalty - workloadPenalty, 2);

            suggestions.Add(new DriverSuggestionResponse(
                driver.Id,
                driver.FullName,
                score,
                distanceKm,
                recentCount,
                reasons));
        }

        IReadOnlyList<DriverSuggestionResponse> ranked = suggestions
            .OrderByDescending(s => s.Score)
            .Take(10)
            .ToList();

        return Result.Success(ranked);
    }

    public async Task<Result<IReadOnlyList<TripConflictResponse>>> GetConflictsAsync(
        Guid driverId,
        DateTimeOffset from,
        DateTimeOffset to,
        Guid tenantId,
        CancellationToken ct = default)
    {
        if (to <= from)
            return Result.Failure<IReadOnlyList<TripConflictResponse>>(
                "The 'to' timestamp must be later than 'from'.");

        var overlapping = await _tripRepo.GetOverlappingTripsForDriverAsync(driverId, from, to, null, ct);
        IReadOnlyList<TripConflictResponse> conflicts = overlapping
            .Where(t => t.TenantId == tenantId)
            .Select(t => new TripConflictResponse(t.Id, t.PlannedStart, t.PlannedEnd, t.Status.ToString()))
            .ToList();

        return Result.Success(conflicts);
    }

    private Task PublishAuditAsync(string actorId, string action, Guid tripId, Guid tenantId, CancellationToken ct) =>
        _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: action,
            ResourceType: "trip",
            ResourceId: tripId.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null), ct);

    private static TripResponse MapToResponse(Trip trip) => new(
        trip.Id,
        trip.TenantId,
        trip.TripType.ToString(),
        new LocationDto(trip.Origin.Lat, trip.Origin.Lon, trip.Origin.Address),
        new LocationDto(trip.Destination.Lat, trip.Destination.Lon, trip.Destination.Address),
        trip.PlannedStart,
        trip.PlannedEnd,
        trip.ActualStart,
        trip.ActualEnd,
        trip.Status.ToString(),
        trip.DriverId,
        trip.VehicleId,
        trip.RequiredVehicleType,
        trip.DistanceKm,
        trip.DurationMinutes,
        trip.CreatedAt,
        trip.UpdatedAt);
}
