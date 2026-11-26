using FluentValidation;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Domain;
using Fleet.Shared.Messaging;
using Microsoft.Extensions.Logging;

namespace Fleet.GpsTrackingService.Application.Services;

public class GpsPingProcessingService : IGpsPingProcessingService
{
    private readonly IGpsPingRepository _pingRepository;
    private readonly IVehiclePositionRepository _positionRepository;
    private readonly IGeofenceEvaluator _geofenceEvaluator;
    private readonly IEventPublisher _eventPublisher;
    private readonly IValidator<GpsPingMessage> _validator;
    private readonly ILogger<GpsPingProcessingService> _logger;

    public GpsPingProcessingService(
        IGpsPingRepository pingRepository,
        IVehiclePositionRepository positionRepository,
        IGeofenceEvaluator geofenceEvaluator,
        IEventPublisher eventPublisher,
        IValidator<GpsPingMessage> validator,
        ILogger<GpsPingProcessingService> logger)
    {
        _pingRepository = pingRepository;
        _positionRepository = positionRepository;
        _geofenceEvaluator = geofenceEvaluator;
        _eventPublisher = eventPublisher;
        _validator = validator;
        _logger = logger;
    }

    public async Task<Result> ProcessPingAsync(GpsPingMessage message, Guid tenantId, CancellationToken ct = default)
    {
        if (tenantId == Guid.Empty)
            return Result.Failure("TenantId is required.");

        var validation = await _validator.ValidateAsync(message, ct);
        if (!validation.IsValid)
        {
            var error = string.Join("; ", validation.Errors.Select(e => e.ErrorMessage));
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Rejected invalid GPS ping {MessageId}: {Error}", message.MessageId, error);
            return Result.Failure(error);
        }
        if (await _pingRepository.ExistsByMessageIdAsync(message.MessageId, ct))
        {
            if (_logger.IsEnabled(LogLevel.Debug))
                _logger.LogDebug("Skipping duplicate GPS ping {MessageId}", message.MessageId);
            return Result.Success();
        }

        var vehicleId = Guid.Parse(message.VehicleId);

        var ping = new GpsPing
        {
            Time = message.Timestamp,
            VehicleId = vehicleId,
            TenantId = tenantId,
            Lat = message.Lat,
            Lon = message.Lon,
            SpeedKph = message.SpeedKph,
            Heading = message.Heading,
            Ignition = message.Ignition,
            OdometerKm = message.OdometerKm,
            MessageId = message.MessageId
        };

        await _pingRepository.InsertAsync(ping, ct);

        var position = VehiclePosition.Create(
            vehicleId,
            tenantId,
            message.Lat,
            message.Lon,
            message.SpeedKph,
            message.Heading,
            message.Ignition,
            message.Timestamp);

        await _positionRepository.UpsertAsync(position, ct);

        await _geofenceEvaluator.EvaluateAsync(
            vehicleId,
            tenantId,
            message.Lat,
            message.Lon,
            message.Timestamp,
            ct);

        await _eventPublisher.PublishAsync(new VehiclePositionUpdated(
            VehicleId: vehicleId,
            TenantId: tenantId,
            Latitude: message.Lat,
            Longitude: message.Lon,
            SpeedKph: message.SpeedKph,
            Heading: message.Heading,
            Ignition: message.Ignition,
            OdometerKm: message.OdometerKm,
            Timestamp: message.Timestamp), ct);

        return Result.Success();
    }
}
