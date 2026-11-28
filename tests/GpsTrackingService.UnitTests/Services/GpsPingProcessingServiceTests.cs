using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Application.Services;
using Fleet.GpsTrackingService.Application.Validators;
using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace GpsTrackingService.UnitTests.Services;

public class GpsPingProcessingServiceTests
{
    private readonly Mock<IGpsPingRepository> _pingRepo = new();
    private readonly Mock<IVehiclePositionRepository> _posRepo = new();
    private readonly Mock<IGeofenceEvaluator> _geofenceEvaluator = new();
    private readonly Mock<IEventPublisher> _eventPublisher = new();
    private readonly GpsPingProcessingService _sut;

    public GpsPingProcessingServiceTests()
    {
        _sut = new GpsPingProcessingService(
            _pingRepo.Object,
            _posRepo.Object,
            _geofenceEvaluator.Object,
            _eventPublisher.Object,
            new GpsPingMessageValidator(),
            NullLogger<GpsPingProcessingService>.Instance);
    }

    private static GpsPingMessage CreateValidPing(Guid? messageId = null, Guid? vehicleId = null) =>
        new(
            MessageId: messageId ?? Guid.NewGuid(),
            VehicleId: (vehicleId ?? Guid.NewGuid()).ToString(),
            Timestamp: DateTimeOffset.UtcNow.AddSeconds(-5),
            Lat: 40.7128,
            Lon: -74.0060,
            SpeedKph: 48.5f,
            Heading: 180f,
            Ignition: true,
            OdometerKm: 12450.5f);

    [Fact]
    public async Task ProcessPingAsync_ValidPing_PersistsEvaluatesAndPublishesWithIgnitionAndOdometer()
    {
        var tenantId = Guid.NewGuid();
        var vehicleId = Guid.NewGuid();
        var msg = CreateValidPing(vehicleId: vehicleId);

        _pingRepo.Setup(r => r.ExistsByMessageIdAsync(msg.MessageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _sut.ProcessPingAsync(msg, tenantId);

        result.IsSuccess.Should().BeTrue();
        _pingRepo.Verify(r => r.InsertAsync(It.Is<GpsPing>(p =>
            p.MessageId == msg.MessageId &&
            p.VehicleId == vehicleId &&
            p.TenantId == tenantId &&
            p.Ignition == true &&
            p.OdometerKm == 12450.5f), It.IsAny<CancellationToken>()), Times.Once);

        _posRepo.Verify(r => r.UpsertAsync(It.Is<VehiclePosition>(v =>
            v.VehicleId == vehicleId && v.TenantId == tenantId), It.IsAny<CancellationToken>()), Times.Once);

        _geofenceEvaluator.Verify(e => e.EvaluateAsync(
            vehicleId, tenantId, msg.Lat, msg.Lon, msg.Timestamp, It.IsAny<CancellationToken>()), Times.Once);

        _eventPublisher.Verify(p => p.PublishAsync(It.Is<VehiclePositionUpdated>(ev =>
            ev.VehicleId == vehicleId &&
            ev.TenantId == tenantId &&
            ev.Ignition == true &&
            ev.OdometerKm == 12450.5f), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ProcessPingAsync_DuplicateMessageId_SkipsAllProcessing()
    {
        var msg = CreateValidPing();
        _pingRepo.Setup(r => r.ExistsByMessageIdAsync(msg.MessageId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.ProcessPingAsync(msg, Guid.NewGuid());

        result.IsSuccess.Should().BeTrue();
        _pingRepo.Verify(r => r.InsertAsync(It.IsAny<GpsPing>(), It.IsAny<CancellationToken>()), Times.Never);
        _posRepo.Verify(r => r.UpsertAsync(It.IsAny<VehiclePosition>(), It.IsAny<CancellationToken>()), Times.Never);
        _geofenceEvaluator.Verify(e => e.EvaluateAsync(
            It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<double>(), It.IsAny<double>(),
            It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.IsAny<VehiclePositionUpdated>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData(95.0, -74.0)]
    [InlineData(-91.0, -74.0)]
    [InlineData(40.7, 185.0)]
    [InlineData(40.7, -181.0)]
    public async Task ProcessPingAsync_InvalidCoordinates_ReturnsFailureAndDoesNotPersist(double lat, double lon)
    {
        var msg = CreateValidPing() with { Lat = lat, Lon = lon };

        var result = await _sut.ProcessPingAsync(msg, Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        _pingRepo.Verify(r => r.InsertAsync(It.IsAny<GpsPing>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisher.Verify(p => p.PublishAsync(
            It.IsAny<VehiclePositionUpdated>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ProcessPingAsync_FarFutureTimestamp_ReturnsFailure()
    {
        var msg = CreateValidPing() with { Timestamp = DateTimeOffset.UtcNow.AddHours(1) };

        var result = await _sut.ProcessPingAsync(msg, Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("future");
    }

    [Fact]
    public async Task ProcessPingAsync_InvalidVehicleGuid_ReturnsFailure()
    {
        var msg = CreateValidPing() with { VehicleId = "not-a-guid" };

        var result = await _sut.ProcessPingAsync(msg, Guid.NewGuid());

        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("GUID");
    }
}
