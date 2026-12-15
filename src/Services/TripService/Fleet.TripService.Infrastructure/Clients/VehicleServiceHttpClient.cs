using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fleet.TripService.Application.Clients;

namespace Fleet.TripService.Infrastructure.Clients;

public class VehicleServiceHttpClient : IVehicleServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public VehicleServiceHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<VehicleInfo?> GetVehicleAsync(
        Guid vehicleId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/internal/vehicles/{vehicleId}");
        request.Headers.Add("X-Tenant-ID", tenantId.ToString());

        using var response = await _httpClient.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();

        var payload = await response.Content.ReadFromJsonAsync<VehiclePayload>(JsonOptions, ct);
        if (payload is null)
            return null;

        var statusText = payload.Status.ValueKind switch
        {
            JsonValueKind.String => payload.Status.GetString() ?? "Unknown",
            JsonValueKind.Number when payload.Status.TryGetInt32(out var code) => code switch
            {
                0 => "Active",
                1 => "Maintenance",
                2 => "Retired",
                _ => "Unknown"
            },
            _ => "Unknown"
        };

        return new VehicleInfo(payload.Id, statusText, payload.Type, payload.DeviceId);
    }

    private sealed record VehiclePayload(Guid Id, JsonElement Status, string? Type, string? DeviceId);
}
