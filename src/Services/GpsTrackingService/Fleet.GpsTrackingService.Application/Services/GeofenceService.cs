using System.Text.Json;
using FluentValidation;
using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Domain;
using Fleet.Shared.Messaging;
using NetTopologySuite.Geometries;
using NetTopologySuite.IO.Converters;

namespace Fleet.GpsTrackingService.Application.Services;

public class GeofenceService : IGeofenceService
{
    private static readonly JsonSerializerOptions GeoJsonOptions = CreateGeoJsonOptions();

    private readonly IGeofenceRepository _geofenceRepository;
    private readonly IEventPublisher _eventPublisher;
    private readonly IValidator<CreateGeofenceRequest> _createValidator;

    public GeofenceService(
        IGeofenceRepository geofenceRepository,
        IEventPublisher eventPublisher,
        IValidator<CreateGeofenceRequest> createValidator)
    {
        _geofenceRepository = geofenceRepository;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
    }

    public async Task<Result<GeofenceResponse>> CreateAsync(
        Guid tenantId,
        CreateGeofenceRequest request,
        string actorId,
        CancellationToken ct = default)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Result.Failure<GeofenceResponse>(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        Geometry? boundary;
        try
        {
            boundary = JsonSerializer.Deserialize<Geometry>(request.Boundary.GetRawText(), GeoJsonOptions);
        }
        catch (JsonException ex)
        {
            return Result.Failure<GeofenceResponse>($"Invalid GeoJSON boundary: {ex.Message}");
        }
        catch (ArgumentException ex)
        {
            return Result.Failure<GeofenceResponse>($"Invalid GeoJSON geometry: {ex.Message}");
        }

        if (boundary is null)
            return Result.Failure<GeofenceResponse>("Geofence boundary could not be parsed.");

        var geofenceResult = Geofence.Create(tenantId, request.Name, boundary);
        if (!geofenceResult.IsSuccess)
            return Result.Failure<GeofenceResponse>(geofenceResult.Error!);

        var geofence = geofenceResult.Value;
        await _geofenceRepository.AddAsync(geofence, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "create",
            ResourceType: "geofence",
            ResourceId: geofence.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null), ct);

        return Result.Success(MapToResponse(geofence));
    }

    public async Task<Result<GeofenceResponse>> GetByIdAsync(
        Guid id,
        Guid tenantId,
        CancellationToken ct = default)
    {
        var geofence = await _geofenceRepository.GetByIdAsync(id, tenantId, ct);
        if (geofence is null)
            return Result.Failure<GeofenceResponse>("Geofence not found.");

        return Result.Success(MapToResponse(geofence));
    }

    public async Task<Result<IReadOnlyList<GeofenceResponse>>> GetActiveByTenantAsync(
        Guid tenantId,
        CancellationToken ct = default)
    {
        var geofences = await _geofenceRepository.GetActiveByTenantAsync(tenantId, ct);
        IReadOnlyList<GeofenceResponse> response = geofences.Select(MapToResponse).ToList();
        return Result.Success(response);
    }

    public async Task<Result> DeactivateAsync(
        Guid id,
        Guid tenantId,
        string actorId,
        CancellationToken ct = default)
    {
        var geofence = await _geofenceRepository.GetByIdAsync(id, tenantId, ct);
        if (geofence is null)
            return Result.Failure("Geofence not found.");

        var result = geofence.Deactivate();
        if (!result.IsSuccess)
            return result;

        await _geofenceRepository.UpdateAsync(geofence, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "delete",
            ResourceType: "geofence",
            ResourceId: geofence.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null), ct);

        return Result.Success();
    }

    private static GeofenceResponse MapToResponse(Geofence geofence)
    {
        var boundaryJson = JsonSerializer.SerializeToElement(geofence.Boundary, GeoJsonOptions);
        return new GeofenceResponse(
            geofence.Id,
            geofence.Name,
            boundaryJson,
            geofence.Active,
            geofence.CreatedAt);
    }

    private static JsonSerializerOptions CreateGeoJsonOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.Add(new GeoJsonConverterFactory());
        return options;
    }
}
