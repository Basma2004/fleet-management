using System.Net;
using System.Net.Http.Json;
using Fleet.FuelService.Application.Interfaces;
using Fleet.FuelService.Api.Controllers;
using FluentAssertions;
using Moq;

namespace FuelService.IntegrationTests;

public class BatchIngestionTests : IClassFixture<FuelApiFactory>
{
    private readonly HttpClient _client;
    private readonly FuelApiFactory _factory;

    public BatchIngestionTests(FuelApiFactory factory)
    {
        _factory = factory;
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Tenant-ID", Guid.NewGuid().ToString());
    }

    private static IngestObdReadingRequest MakeRequest(int readingId)
        => new(
            ReadingId: readingId,
            TenantVehicleId: Guid.NewGuid(),
            DeviceVehicleId: null,
            Ts: DateTimeOffset.UtcNow,
            DistanceKm: 100,
            AvgSpeed: 60,
            IdleRatio: 0.1,
            LoadFactor: 0.5,
            AmbientTemp: 20,
            HarshEvents: 0,
            Lp100: 10.0,
            ParkedDropL: 0.0,
            FuelUsedL: 10.0);

    [Fact]
    public async Task BatchIngest_SingleReading_Returns207()
    {
        var requests = new[] { MakeRequest(1001) };
        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", requests);
        response.StatusCode.Should().Be(HttpStatusCode.MultiStatus);
    }

    [Fact]
    public async Task BatchIngest_DuplicateReading_Returns200ForDuplicate()
    {
        var request = MakeRequest(2001);
        // First ingest
        await _client.PostAsJsonAsync("/api/v1/obd/readings", new[] { request });
        // Second ingest (duplicate)
        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", new[] { request });
        response.StatusCode.Should().Be(HttpStatusCode.MultiStatus);

        var body = await response.Content.ReadFromJsonAsync<BatchIngestionResponse>();
        body.Should().NotBeNull();
        body!.Results.Should().HaveCount(1);
        body.Results[0].Status.Should().Be(200); // duplicate = 200, not 201
    }

    [Fact]
    public async Task BatchIngest_EmptyBatch_Returns400()
    {
        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", Array.Empty<IngestObdReadingRequest>());
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task BatchIngest_AnomalousReading_CreatesRuleBasedAlert()
    {
        // Large parked_drop_l → rule-based alert
        var request = MakeRequest(3001) with { ParkedDropL = 25.0, Lp100 = 11.0 };
        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", new[] { request });
        response.StatusCode.Should().Be(HttpStatusCode.MultiStatus);

        var body = await response.Content.ReadFromJsonAsync<BatchIngestionResponse>();
        body!.Results[0].AlertIds.Should().HaveCountGreaterThan(0);
    }

    [Fact]
    public async Task BatchIngest_MlAnomalyInShadowMode_NoAlertFromMl()
    {
        // ML mock returns anomaly, but WriteAlerts=false (shadow mode) → no ML alert
        _factory.MlSidecarMock
            .Setup(c => c.PredictAsync(It.IsAny<MlPredictRequest>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new MlPredictResponse(true, "high_consumption", "medium", 0.60, 11.0, "iforest_v1"));

        var request = MakeRequest(4001) with { Lp100 = 12.0 };
        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", new[] { request });
        response.StatusCode.Should().Be(HttpStatusCode.MultiStatus);

        // Shadow mode: no alert written from ML (rule-based also shouldn't fire for normal lp100)
        var body = await response.Content.ReadFromJsonAsync<BatchIngestionResponse>();
        body!.Results[0].AlertIds.Should().BeEmpty();
    }
}

public record BatchIngestionResponse(List<IngestionItemResult> Results);
public record IngestionItemResult(int ReadingId, int Status, string? Error, List<int> AlertIds);
