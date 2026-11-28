using System.Net;
using System.Net.Http.Json;
using Fleet.FuelService.Api.Controllers;
using FluentAssertions;

namespace FuelService.IntegrationTests;

public class AlertLifecycleTests : IClassFixture<FuelApiFactory>
{
    private readonly HttpClient _client;

    public AlertLifecycleTests(FuelApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Tenant-ID", Guid.NewGuid().ToString());
    }

    private async Task<int> CreateAlertViaIngestion(int readingId)
    {
        // Ingest anomalous reading to create an alert
        var request = new IngestObdReadingRequest(
            readingId, Guid.NewGuid(), null, DateTimeOffset.UtcNow,
            100, 60, 0.1, 0.5, 20, 0, 10.0, 25.0, 10.0); // parked_drop_l=25 triggers alert

        var response = await _client.PostAsJsonAsync("/api/v1/obd/readings", new[] { request });
        var body = await response.Content.ReadFromJsonAsync<BatchIngestionResponse>();
        return body!.Results[0].AlertIds.First();
    }

    [Fact]
    public async Task AlertLifecycle_NewToUnderReviewToConfirmed()
    {
        var alertId = await CreateAlertViaIngestion(5001);

        // Start review
        var reviewResp = await _client.PatchAsJsonAsync(
            $"/api/v1/fuel/alerts/{alertId}/status",
            new UpdateStatusRequest("start_review"));
        reviewResp.StatusCode.Should().Be(HttpStatusCode.OK);

        // Confirm
        var confirmResp = await _client.PatchAsJsonAsync(
            $"/api/v1/fuel/alerts/{alertId}/status",
            new UpdateStatusRequest("confirm", "Confirmed after inspection"));
        confirmResp.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Alert_InvalidTransition_Returns422()
    {
        var alertId = await CreateAlertViaIngestion(5002);

        // Trying to confirm without starting review first → 422
        var response = await _client.PatchAsJsonAsync(
            $"/api/v1/fuel/alerts/{alertId}/status",
            new UpdateStatusRequest("confirm"));
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}

public record UpdateStatusRequest(string Action, string? Note = null);
