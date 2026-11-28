using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fleet.TripService.Application.Clients;

namespace Fleet.TripService.Infrastructure.Clients;

public class GpsServiceHttpClient : IGpsServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public GpsServiceHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<VehiclePositionInfo?> GetVehiclePositionAsync(
        Guid vehicleId,
        CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync(
            $"/api/internal/vehicles/{vehicleId}/position", ct);

        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<VehiclePositionInfo>(JsonOptions, ct);
    }

    public async Task<decimal?> GetDistanceAsync(
        Guid vehicleId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        var fromParam = Uri.EscapeDataString(from.ToString("O"));
        var toParam = Uri.EscapeDataString(to.ToString("O"));

        using var response = await _httpClient.GetAsync(
            $"/api/internal/vehicles/{vehicleId}/distance?from={fromParam}&to={toParam}", ct);

        if (!response.IsSuccessStatusCode)
            return null;

        var result = await response.Content.ReadFromJsonAsync<DistancePayload>(JsonOptions, ct);
        if (result is null || string.Equals(result.Method, "none", StringComparison.OrdinalIgnoreCase))
            return null;

        return result.DistanceKm;
    }

    private sealed record DistancePayload(decimal DistanceKm, string Method);
}
