using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.Configuration;
using Fleet.TripService.Application.Utils;
using Fleet.TripService.Domain.Entities;
using Fleet.TripService.Domain.Enums;
using Fleet.TripService.Domain.Repositories;
using Fleet.TripService.Domain.ValueObjects;
using MassTransit;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Fleet.TripService.Infrastructure.Messaging;

public class VehiclePositionUpdatedConsumer : IConsumer<VehiclePositionUpdated>
{
    private readonly ITripRepository _tripRepo;
    private readonly IGpsServiceClient _gpsClient;
    private readonly IEventPublisher _eventPublisher;
    private readonly TripLifecycleOptions _options;
    private readonly ILogger<VehiclePositionUpdatedConsumer> _logger;

    public VehiclePositionUpdatedConsumer(
        ITripRepository tripRepo,
        IGpsServiceClient gpsClient,
        IEventPublisher eventPublisher,
        IOptions<TripLifecycleOptions> options,
        ILogger<VehiclePositionUpdatedConsumer> logger)
    {
        _tripRepo = tripRepo;
        _gpsClient = gpsClient;
        _eventPublisher = eventPublisher;
        _options = options.Value;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<VehiclePositionUpdated> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var isMoving = (msg.SpeedKph ?? 0) > _options.MovementSpeedThresholdKph
                       && (msg.Ignition ?? true);

        // 1. Check if vehicle already has an active InProgress trip
        var activeTrip = await _tripRepo.GetActiveTripForVehicleAsync(msg.VehicleId, msg.TenantId, ct);

        if (activeTrip is not null)
        {
            activeTrip.UpdateMovementState(isMoving, msg.Ignition, msg.Timestamp);

            if (activeTrip.TripType == TripType.AutoRecorded && isMoving)
            {
                activeTrip.UpdateDestination(new Location(msg.Latitude, msg.Longitude, null));
            }

            if (!isMoving && activeTrip.StationarySince.HasValue)
            {
                var stationaryDuration = msg.Timestamp - activeTrip.StationarySince.Value;
                if (ShouldCompleteTrip(activeTrip, msg, stationaryDuration, _options))
                {
                    var distanceKm = await _gpsClient.GetDistanceAsync(
                        msg.VehicleId,
                        activeTrip.ActualStart!.Value,
                        msg.Timestamp,
                        ct);

                    var completeResult = activeTrip.TripType == TripType.AutoRecorded
                        ? activeTrip.CompleteAutoTrip(
                            new Location(msg.Latitude, msg.Longitude, null),
                            distanceKm,
                            msg.Timestamp)
                        : activeTrip.CompleteTrip(distanceKm, msg.Timestamp);

                    if (completeResult.IsSuccess)
                    {
                        await _tripRepo.UpdateAsync(activeTrip, ct);

                        if (_logger.IsEnabled(LogLevel.Information))
                            _logger.LogInformation(
                                "Auto-completed {TripType} trip {TripId} for vehicle {VehicleId} (distance={DistanceKm} km, duration={DurationMin} min)",
                                activeTrip.TripType, activeTrip.Id, msg.VehicleId, activeTrip.DistanceKm, activeTrip.DurationMinutes);

                        await _eventPublisher.PublishAsync(new TripCompleted(
                            activeTrip.Id,
                            activeTrip.TenantId,
                            activeTrip.DriverId,
                            activeTrip.VehicleId!.Value,
                            activeTrip.TripType.ToString(),
                            activeTrip.DistanceKm,
                            activeTrip.DurationMinutes!.Value,
                            activeTrip.ActualEnd!.Value), ct);

                        await _eventPublisher.PublishAsync(new AuditEvent(
                            EventId: Guid.NewGuid(),
                            ActorId: "system",
                            ActorType: "system",
                            Action: "auto_complete",
                            ResourceType: "trip",
                            ResourceId: activeTrip.Id.ToString(),
                            TenantId: activeTrip.TenantId,
                            Timestamp: msg.Timestamp,
                            CorrelationId: null), ct);

                        return;
                    }
                }
            }

            await _tripRepo.UpdateAsync(activeTrip, ct);
            return;
        }

        // 2. No active trip: if vehicle is stationary, ignore heartbeat pings
        if (!isMoving)
            return;

        // 3. Check for an upcoming Assigned scheduled trip within the start grace window
        var assignedTrip = await _tripRepo.GetNextAssignedTripForVehicleAsync(
            msg.VehicleId,
            msg.TenantId,
            msg.Timestamp,
            _options.ScheduledStartGraceWindow,
            ct);

        if (assignedTrip is not null)
        {
            var startResult = assignedTrip.StartTrip(msg.Timestamp);
            if (startResult.IsSuccess)
            {
                await _tripRepo.UpdateAsync(assignedTrip, ct);

                if (_logger.IsEnabled(LogLevel.Information))
                    _logger.LogInformation(
                        "Auto-started scheduled trip {TripId} for vehicle {VehicleId}",
                        assignedTrip.Id, msg.VehicleId);

                await _eventPublisher.PublishAsync(new TripStarted(
                    assignedTrip.Id,
                    assignedTrip.TenantId,
                    assignedTrip.DriverId,
                    assignedTrip.VehicleId!.Value,
                    assignedTrip.TripType.ToString(),
                    assignedTrip.ActualStart!.Value), ct);
            }

            return;
        }

        // 4. No active or upcoming scheduled trip -> auto-create an AutoRecorded trip
        var autoTrip = Trip.CreateAutoRecorded(
            msg.TenantId,
            msg.VehicleId,
            new Location(msg.Latitude, msg.Longitude, null),
            msg.Timestamp);

        await _tripRepo.AddAsync(autoTrip, ct);

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation(
                "Auto-created AutoRecorded trip {TripId} for vehicle {VehicleId}",
                autoTrip.Id, msg.VehicleId);

        await _eventPublisher.PublishAsync(new TripStarted(
            autoTrip.Id,
            autoTrip.TenantId,
            autoTrip.DriverId,
            autoTrip.VehicleId!.Value,
            autoTrip.TripType.ToString(),
            autoTrip.ActualStart!.Value), ct);
    }

    private static bool ShouldCompleteTrip(
        Trip trip,
        VehiclePositionUpdated msg,
        TimeSpan stationaryDuration,
        TripLifecycleOptions opts)
    {
        if (trip.TripType == TripType.Scheduled)
        {
            var distanceMeters = GeoUtils.HaversineDistanceMeters(
                msg.Latitude,
                msg.Longitude,
                trip.Destination.Lat,
                trip.Destination.Lon);

            if (distanceMeters > opts.ArrivalRadiusMeters)
                return false;

            var requiredMinutes = msg.Ignition == false
                ? opts.ScheduledArrivalIgnitionOffMinutes
                : opts.ScheduledArrivalIgnitionOnMinutes;

            return stationaryDuration.TotalMinutes >= requiredMinutes;
        }

        // AutoRecorded trip: wait for confirmed idle duration (ignition-aware)
        var autoRequiredMinutes = msg.Ignition == false
            ? opts.AutoTripIdleCompleteMinutes
            : opts.AutoTripIdleIgnitionOnCompleteMinutes;

        return stationaryDuration.TotalMinutes >= autoRequiredMinutes;
    }
}

public class VehiclePositionUpdatedConsumerDefinition : ConsumerDefinition<VehiclePositionUpdatedConsumer>
{
    public VehiclePositionUpdatedConsumerDefinition()
    {
        EndpointName = "trip-service-position-updates";
        ConcurrentMessageLimit = 16;
    }

    protected override void ConfigureConsumer(
        IReceiveEndpointConfigurator endpointConfigurator,
        IConsumerConfigurator<VehiclePositionUpdatedConsumer> consumerConfigurator,
        IRegistrationContext context)
    {
        endpointConfigurator.PrefetchCount = 16;
        endpointConfigurator.UseMessageRetry(r => r.Intervals(500, 1000, 2000));
    }
}
