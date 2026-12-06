using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Fleet.DriverService.Application.DTOs;

namespace DriverService.IntegrationTests;

[Collection("DriverApi")]
public class DriverAvailabilityTests
{
    private readonly HttpClient _client;
    private readonly Guid _tenantId = Guid.NewGuid();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));
    private static DateOnly PastExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));

    public DriverAvailabilityTests(DriverApiFactory factory)
    {
        _client = factory.CreateAuthenticatedClient(_tenantId);
        _client.DefaultRequestHeaders.Add("X-Tenant-ID", _tenantId.ToString());
    }

    [Fact]
    public async Task GetAvailable_WithThreeDrivers_ShouldReturnOnlyEligibleDriver()
    {
        // 1. Eligible driver: Available + valid license
        var eligibleResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Eligible Driver", "DL-AV-1", FutureExpiry, null, null));
        var eligible = (await eligibleResp.Content.ReadFromJsonAsync<DriverResponse>())!;

        // 2. Busy driver: OnTrip + valid license
        var busyResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Busy Driver", "DL-AV-2", FutureExpiry, null, null));
        var busy = (await busyResp.Content.ReadFromJsonAsync<DriverResponse>())!;
        await _client.PatchAsJsonAsync($"/api/v1/drivers/{busy.Id}/status", new ChangeDriverStatusRequest("OnTrip"));

        // 3. Expired-license driver: create valid, then expire license via PUT
        var expiredResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Expired License Driver", "DL-AV-3", FutureExpiry, null, null));
        var expired = (await expiredResp.Content.ReadFromJsonAsync<DriverResponse>())!;
        await _client.PutAsJsonAsync(
            $"/api/v1/drivers/{expired.Id}",
            new UpdateDriverRequest("Expired License Driver", "DL-AV-3", PastExpiry, null, null));

        // Act: Query /api/v1/drivers/available
        var from = Uri.EscapeDataString(DateTimeOffset.UtcNow.ToString("O"));
        var to = Uri.EscapeDataString(DateTimeOffset.UtcNow.AddHours(4).ToString("O"));
        var response = await _client.GetAsync($"/api/v1/drivers/available?from={from}&to={to}");

        // Assert: ONLY the eligible driver is returned
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var available = await response.Content.ReadFromJsonAsync<List<AvailableDriverResponse>>();
        available.Should().NotBeNull();
        available!.Should().ContainSingle(d => d.Id == eligible.Id && d.FullName == "Eligible Driver");
    }

    [Fact]
    public async Task InternalAvailabilityEndpoint_ShouldRequireApiKeyAndReturnAccurateSnapshot()
    {
        // Arrange: create an available driver
        var createResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Internal Check Driver", "DL-INT-001", FutureExpiry, null, null));
        var driver = (await createResp.Content.ReadFromJsonAsync<DriverResponse>())!;

        // 1. Without X-Internal-Api-Key → 401 Unauthorized
        var unauthResponse = await _client.GetAsync($"/api/internal/drivers/{driver.Id}/availability");
        unauthResponse.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        // 2. With valid X-Internal-Api-Key → 200 OK
        using var authedRequest = new HttpRequestMessage(
            HttpMethod.Get,
            $"/api/internal/drivers/{driver.Id}/availability");
        authedRequest.Headers.Add("X-Internal-Api-Key", DriverApiFactory.TestInternalApiKey);

        var okResponse = await _client.SendAsync(authedRequest);
        okResponse.StatusCode.Should().Be(HttpStatusCode.OK);

        var snapshot = await okResponse.Content.ReadFromJsonAsync<DriverAvailabilityCheckResponse>();
        snapshot.Should().NotBeNull();
        snapshot!.IsAvailable.Should().BeTrue();
        snapshot.IsLicenseValid.Should().BeTrue();
        snapshot.Status.Should().Be("Available");
    }
}
