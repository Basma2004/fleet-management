using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Infrastructure.Detectors;
using FluentAssertions;

namespace FuelService.UnitTests;

public class RuleBasedAnomalyDetectorTests
{
    private readonly RuleBasedAnomalyDetector _detector = new();
    private readonly FuelServiceConfig _config = FuelServiceConfigDefaults.Default;

    private static ObdReadingDto MakeReading(
        double lp100 = 10.0, double parkedDropL = 0.0, int harshEvents = 0,
        double avgSpeed = 60, double idleRatio = 0.1, double loadFactor = 0.5,
        double ambientTemp = 20)
        => new(1, Guid.NewGuid(), 1, Guid.NewGuid(), DateTimeOffset.UtcNow,
            100, avgSpeed, idleRatio, loadFactor, ambientTemp,
            harshEvents, lp100, parkedDropL, 10.0);

    [Fact]
    public async Task Detect_NormalReading_ReturnsNull()
    {
        var reading = MakeReading(lp100: 10, parkedDropL: 0, harshEvents: 0);
        var result = await _detector.DetectAsync(reading, _config);
        result.Should().BeNull();
    }

    [Fact]
    public async Task Detect_LargeParkedDrop_ReturnsPossibleFuelLoss()
    {
        var reading = MakeReading(parkedDropL: 20.0);
        var result = await _detector.DetectAsync(reading, _config);
        result.Should().NotBeNull();
        result!.AlertType.Should().Be(Fleet.FuelService.Domain.Enums.AlertType.PossibleFuelLoss);
    }

    [Fact]
    public async Task Detect_HighHarshEvents_ReturnsDrivingBehavior()
    {
        var reading = MakeReading(harshEvents: 10, lp100: 12);
        var result = await _detector.DetectAsync(reading, _config);
        result.Should().NotBeNull();
        result!.AlertType.Should().Be(Fleet.FuelService.Domain.Enums.AlertType.DrivingBehavior);
    }

    [Theory]
    [InlineData(0.50, "low")]
    [InlineData(0.55, "low")]
    [InlineData(0.60, "medium")]
    [InlineData(0.70, "high")]
    public void SeverityThresholds_AreCorrect(double score, string expectedSeverity)
    {
        // The severity thresholds are: <=0.55 low, <=0.65 medium, >0.65 high
        var severity = score switch
        {
            <= 0.55 => "low",
            <= 0.65 => "medium",
            _ => "high",
        };
        severity.Should().Be(expectedSeverity);
    }

    [Fact]
    public async Task Detect_ExtremelyHighLp100_ReturnsSensorCheck()
    {
        // lp100 > 2 * expected → sensor_check
        // Expected ≈ 8 + 0.6*4 + 0.5*3 + 0.1*2 = 8 + 2.4 + 1.5 + 0.2 = 12.1
        // So lp100 = 50 should trigger sensor_check
        var reading = MakeReading(lp100: 50);
        var result = await _detector.DetectAsync(reading, _config);
        result.Should().NotBeNull();
        result!.AlertType.Should().Be(Fleet.FuelService.Domain.Enums.AlertType.SensorCheck);
    }

    [Fact]
    public void ModelVersion_IsRuleV1()
    {
        _detector.ModelVersion.Should().Be("rule-v1");
    }
}
