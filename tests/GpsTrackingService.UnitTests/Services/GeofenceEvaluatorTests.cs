using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.GpsTrackingService.Infrastructure.Services;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using NetTopologySuite.Geometries;

namespace GpsTrackingService.UnitTests.Services;

public class GeofenceEvaluatorTests
{
    private static readonly GeometryFactory Factory = new(new PrecisionModel(), 4326);

    private readonly Mock<IGeofenceRepository> _geofenceRepo = new();
    private readonly Mock<IVehicleGeofenceStateRepository> _stateRepo = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly GeofenceEvaluator _sut;

    public GeofenceEvaluatorTests()
    {
        _sut = new GeofenceEvaluator(
            _geofenceRepo.Object,
            _stateRepo.Object,
            _eventPublisher.Object,
            NullLogger<GeofenceEvaluator>.Instance);
    }

    private static Geofence CreateGeofence(Guid tenantId)
    {
        var poly = Factory.CreatePolygon(
        [
            new Coordinate(-74.01, 40.70),
            new Coordinate(-74.00, 40.70),
            new Coordinate(-74.00, 40.72),
            new Coordinate(-74.01, 40.72),
            new Coordinate(-74.01, 40.70)
        ]);
        return Geofence.Create(tenantId, "Depot", poly).Value;
    }

    [Fact]
    public async Task EvaluateAsync_NoActiveGeofences_DoesNothing()
    {
        var tenantId = Guid.NewGuid();
        _geofenceRepo.Setup(r => r.GetActiveByTenantAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Geofence>());

        await _sut.EvaluateAsync(Guid.NewGuid(), tenantId, 40.71, -74.005, DateTimeOffset.UtcNow);

        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<GeofenceEntered>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<GeofenceExited>(), It.IsAny<CancellationToken>()), Times.Never);
        _stateRepo.Verify(s => s.UpsertAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<bool>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EvaluateAsync_VehicleEntersGeofence_PublishesEnteredAndAuditEvent()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var geofence = CreateGeofence(tenantId);
        var now = DateTimeOffset.UtcNow;

        _geofenceRepo.Setup(r => r.GetActiveByTenantAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { geofence });
        _geofenceRepo.Setup(r => r.GetGeofencesContainingPointAsync(tenantId, 40.71, -74.005, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { geofence });
        _stateRepo.Setup(s => s.GetStatesAsync(vehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<VehicleGeofenceState>());

        await _sut.EvaluateAsync(vehicleId, tenantId, 40.71, -74.005, now);

        _eventPublisher.Verify(p => p.PublishAsync(It.Is<GeofenceEntered>(e =>
            e.VehicleId == vehicleId && e.GeofenceId == geofence.Id && e.TenantId == tenantId),
            It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisher.Verify(p => p.PublishAsync(It.Is<AuditEvent>(a =>
            a.Action == "geofence_entered" && a.ResourceId == geofence.Id.ToString()),
            It.IsAny<CancellationToken>()), Times.Once);
        _stateRepo.Verify(s => s.UpsertAsync(vehicleId, geofence.Id, true, now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EvaluateAsync_VehicleExitsGeofence_PublishesExitedAndAuditEvent()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var geofence = CreateGeofence(tenantId);
        var now = DateTimeOffset.UtcNow;

        _geofenceRepo.Setup(r => r.GetActiveByTenantAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { geofence });
        _geofenceRepo.Setup(r => r.GetGeofencesContainingPointAsync(tenantId, 40.80, -74.005, It.IsAny<CancellationToken>()))
            .ReturnsAsync(Array.Empty<Geofence>());
        _stateRepo.Setup(s => s.GetStatesAsync(vehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new VehicleGeofenceState { VehicleId = vehicleId, GeofenceId = geofence.Id, IsInside = true, LastChecked = now.AddMinutes(-1) }
            });

        await _sut.EvaluateAsync(vehicleId, tenantId, 40.80, -74.005, now);

        _eventPublisher.Verify(p => p.PublishAsync(It.Is<GeofenceExited>(e =>
            e.VehicleId == vehicleId && e.GeofenceId == geofence.Id && e.TenantId == tenantId),
            It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisher.Verify(p => p.PublishAsync(It.Is<AuditEvent>(a =>
            a.Action == "geofence_exited"), It.IsAny<CancellationToken>()), Times.Once);
        _stateRepo.Verify(s => s.UpsertAsync(vehicleId, geofence.Id, false, now, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EvaluateAsync_VehicleStaysInside_DoesNotPublishEvents()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var geofence = CreateGeofence(tenantId);
        var now = DateTimeOffset.UtcNow;

        _geofenceRepo.Setup(r => r.GetActiveByTenantAsync(tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { geofence });
        _geofenceRepo.Setup(r => r.GetGeofencesContainingPointAsync(tenantId, 40.71, -74.005, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[] { geofence });
        _stateRepo.Setup(s => s.GetStatesAsync(vehicleId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new VehicleGeofenceState { VehicleId = vehicleId, GeofenceId = geofence.Id, IsInside = true, LastChecked = now.AddMinutes(-1) }
            });

        await _sut.EvaluateAsync(vehicleId, tenantId, 40.71, -74.005, now);

        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<GeofenceEntered>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisher.Verify(p => p.PublishAsync(It.IsAny<GeofenceExited>(), It.IsAny<CancellationToken>()), Times.Never);
        _stateRepo.Verify(s => s.UpsertAsync(vehicleId, geofence.Id, true, now, It.IsAny<CancellationToken>()), Times.Once);
    }
}
