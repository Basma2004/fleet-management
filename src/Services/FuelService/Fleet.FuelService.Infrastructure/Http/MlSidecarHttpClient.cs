using System.Net.Http.Json;
using System.Text.Json.Serialization;
using Fleet.FuelService.Application.Interfaces;
using Microsoft.Extensions.Logging;

namespace Fleet.FuelService.Infrastructure.Http;

/// <summary>
/// HTTP client for the Python ML sidecar. Wrapped in Polly policies (timeout 500ms, retry, circuit breaker).
/// </summary>
public sealed class MlSidecarHttpClient : IMlSidecarClient
{
    private readonly HttpClient _httpClient;
    private readonly ILogger<MlSidecarHttpClient> _logger;

    public MlSidecarHttpClient(HttpClient httpClient, ILogger<MlSidecarHttpClient> logger)
    {
        _httpClient = httpClient;
        _logger = logger;
    }

    public async Task<MlPredictResponse?> PredictAsync(MlPredictRequest request, CancellationToken ct = default)
    {
        var payload = new
        {
            vehicle_id = request.VehicleId,
            avg_speed = request.AvgSpeed,
            idle_ratio = request.IdleRatio,
            load_factor = request.LoadFactor,
            ambient_temp = request.AmbientTemp,
            harsh_events = request.HarshEvents,
            lp100 = request.Lp100,
            parked_drop_l = request.ParkedDropL,
            fuel_used_l = request.FuelUsedL,
            distance_km = request.DistanceKm,
        };

        var response = await _httpClient.PostAsJsonAsync("/predict", payload, ct);
        response.EnsureSuccessStatusCode();

        var result = await response.Content.ReadFromJsonAsync<SidecarPredictResponse>(ct);
        if (result is null) return null;

        return new MlPredictResponse(
            IsAnomaly: result.IsAnomaly,
            AlertType: result.AlertType,
            Severity: result.Severity,
            AnomalyScore: result.AnomalyScore,
            ExpectedLp100: result.ExpectedLp100,
            ModelVersion: result.ModelVersion ?? "iforest_v1",
            Note: result.Note);
    }

    public async Task<bool> IsHealthyAsync(CancellationToken ct = default)
    {
        try
        {
            var response = await _httpClient.GetAsync("/health", ct);
            return response.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    // JSON snake_case response DTO
    private sealed class SidecarPredictResponse
    {
        [JsonPropertyName("is_anomaly")]
        public bool IsAnomaly { get; set; }

        [JsonPropertyName("alert_type")]
        public string? AlertType { get; set; }

        [JsonPropertyName("severity")]
        public string? Severity { get; set; }

        [JsonPropertyName("anomaly_score")]
        public double AnomalyScore { get; set; }

        [JsonPropertyName("expected_lp100")]
        public double ExpectedLp100 { get; set; }

        [JsonPropertyName("model_version")]
        public string? ModelVersion { get; set; }

        [JsonPropertyName("note")]
        public string? Note { get; set; }
    }
}
