using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Fleet.TripService.Application.Clients;

namespace Fleet.TripService.Infrastructure.Clients;

public class DriverServiceHttpClient : IDriverServiceClient
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly HttpClient _httpClient;

    public DriverServiceHttpClient(HttpClient httpClient)
    {
        _httpClient = httpClient;
    }

    public async Task<DriverAvailabilityInfo?> GetDriverAvailabilityAsync(
        Guid driverId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/internal/drivers/{driverId}/availability");
        request.Headers.Add("X-Tenant-ID", tenantId.ToString());

        using var response = await _httpClient.SendAsync(request, ct);
        if (response.StatusCode == HttpStatusCode.NotFound)
            return null;

        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<DriverAvailabilityInfo>(JsonOptions, ct);
    }

    public async Task<IReadOnlyList<AvailableDriverInfo>> GetAvailableDriversAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        var fromParam = Uri.EscapeDataString(from.ToString("O"));
        var toParam = Uri.EscapeDataString(to.ToString("O"));

        using var request = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/internal/drivers/available?from={fromParam}&to={toParam}");
        request.Headers.Add("X-Tenant-ID", tenantId.ToString());

        using var response = await _httpClient.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var drivers = await response.Content.ReadFromJsonAsync<List<AvailableDriverInfo>>(JsonOptions, ct);
        return drivers ?? [];
    }
}
