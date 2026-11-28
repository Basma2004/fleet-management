using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Domain.Enums;
using Fleet.FuelService.Infrastructure.Detectors;
using Fleet.FuelService.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Moq;

namespace FuelService.UnitTests;

public class MlAnomalyDetectorTests
{
    private static ObdReadingDto MakeReading(double lp100 = 10.0, double parkedDropL = 0.0, int harshEvents = 0)
        => new(1, Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow,
            100, 60, 0.1, 0.5, 20, harshEvents, lp100, parkedDropL, 10.0);

    private static FuelDbContext CreateInMemoryDb()
    {
        var options = new DbContextOptionsBuilder<FuelDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new FuelDbContext(options);
    }

    [Fact]
    public async Task Detect_WhenMlDisabled_ReturnsNull()
    {
        var mockClient = new Mock<IMlSidecarClient>();
        var options = Options.Create(new MlOptions { Enabled = false });
        using var db = CreateInMemoryDb();
        var detector = new MlAnomalyDetector(mockClient.Object, db, options, NullLogger<MlAnomalyDetector>.Instance);
        var config = FuelServiceConfigDefaults.Default;
        var reading = MakeReading();

        var result = await detector.DetectAsync(reading, config);

        result.Should().BeNull();
        mockClient.Verify(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task Detect_WhenSidecarReturnsNoAnomaly_ReturnsNull()
    {
        var mockClient = new Mock<IMlSidecarClient>();
        mockClient.Setup(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MlPredictResponse(false, null, null, 0.3, 10.0, "iforest_v1"));

        var options = Options.Create(new MlOptions { Enabled = true, WriteAlerts = false });
        using var db = CreateInMemoryDb();
        var detector = new MlAnomalyDetector(mockClient.Object, db, options, NullLogger<MlAnomalyDetector>.Instance);

        var result = await detector.DetectAsync(MakeReading(), FuelServiceConfigDefaults.Default);

        result.Should().BeNull();
    }

    [Fact]
    public async Task Detect_WhenSidecarReturnsAnomaly_ReturnsResult()
    {
        var mockClient = new Mock<IMlSidecarClient>();
        mockClient.Setup(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MlPredictResponse(true, "possible_fuel_loss", "high", 0.75, 11.5, "iforest_v1",
                "Parked fuel drop detected — please inspect."));

        var options = Options.Create(new MlOptions { Enabled = true, WriteAlerts = false });
        using var db = CreateInMemoryDb();
        var detector = new MlAnomalyDetector(mockClient.Object, db, options, NullLogger<MlAnomalyDetector>.Instance);

        var result = await detector.DetectAsync(MakeReading(parkedDropL: 20.0), FuelServiceConfigDefaults.Default);

        result.Should().NotBeNull();
        result!.AlertType.Should().Be(AlertType.PossibleFuelLoss);
        result.Severity.Should().Be(AlertSeverity.High);
        result.ModelVersion.Should().Be("iforest_v1");
    }

    [Fact]
    public async Task Detect_WhenSidecarThrows_ReturnsNullGracefully()
    {
        var mockClient = new Mock<IMlSidecarClient>();
        mockClient.Setup(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new HttpRequestException("Circuit open"));

        var options = Options.Create(new MlOptions { Enabled = true, WriteAlerts = false });
        using var db = CreateInMemoryDb();
        var detector = new MlAnomalyDetector(mockClient.Object, db, options, NullLogger<MlAnomalyDetector>.Instance);

        var result = await detector.DetectAsync(MakeReading(), FuelServiceConfigDefaults.Default);

        // Should return null (not throw) — circuit breaker failure is logged, not propagated
        result.Should().BeNull();
    }

    [Fact]
    public async Task ShadowMode_InferencesLogged_NoAlertWritten()
    {
        // With WriteAlerts=false, ML detector logs but the ObdIngestionService should not write alert
        // This test verifies the ML detector itself produces the result (ingestion service respects WriteAlerts)
        var mockClient = new Mock<IMlSidecarClient>();
        mockClient.Setup(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MlPredictResponse(true, "high_consumption", "medium", 0.60, 12.0, "iforest_v1"));

        var options = Options.Create(new MlOptions { Enabled = true, WriteAlerts = false });
        using var db = CreateInMemoryDb();
        var detector = new MlAnomalyDetector(mockClient.Object, db, options, NullLogger<MlAnomalyDetector>.Instance);

        var result = await detector.DetectAsync(MakeReading(), FuelServiceConfigDefaults.Default);

        result.Should().NotBeNull();
        result!.ModelVersion.Should().Be("iforest_v1");
        // Inference log should be written
        var logs = await db.MlInferenceLogs.ToListAsync();
        logs.Should().HaveCount(1);
        logs[0].AlertWritten.Should().BeFalse(); // shadow mode
    }
}
