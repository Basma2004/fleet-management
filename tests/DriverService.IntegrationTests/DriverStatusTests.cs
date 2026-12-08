using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Fleet.DriverService.Application.DTOs;

namespace DriverService.IntegrationTests;

[Collection("DriverApi")]
public class DriverStatusTests
{
    private readonly HttpClient _client;
    private readonly Guid _tenantId = Guid.NewGuid();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));

    public DriverStatusTests(DriverApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Tenant-ID", _tenantId.ToString());
    }

    [Fact]
    public async Task ChangeStatus_ShouldAllowValidTransitionsAndRejectInvalidOnes()
    {
        // Arrange: create driver (starts as Available)
        var createResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Status Driver", "DL-STAT-001", FutureExpiry, null, null));
        var driver = await createResp.Content.ReadFromJsonAsync<DriverResponse>();

        // 1. Valid: Available → OnTrip
        var toOnTrip = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver!.Id}/status",
            new ChangeDriverStatusRequest("OnTrip"));
        toOnTrip.StatusCode.Should().Be(HttpStatusCode.OK);
        (await toOnTrip.Content.ReadFromJsonAsync<DriverResponse>())!.Status.Should().Be("OnTrip");

        // 2. Invalid: OnTrip → OffDuty (must return to Available first) → 400
        var invalidJump = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver.Id}/status",
            new ChangeDriverStatusRequest("OffDuty"));
        invalidJump.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 3. Valid: OnTrip → Unavailable (admin suspend)
        var suspend = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver.Id}/status",
            new ChangeDriverStatusRequest("Unavailable"));
        suspend.StatusCode.Should().Be(HttpStatusCode.OK);

        // 4. Invalid: Unavailable → OnTrip (cannot skip Available) → 400
        var skipAvailable = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver.Id}/status",
            new ChangeDriverStatusRequest("OnTrip"));
        skipAvailable.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // 5. Valid: Unavailable → Available
        var backToAvailable = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver.Id}/status",
            new ChangeDriverStatusRequest("Available"));
        backToAvailable.StatusCode.Should().Be(HttpStatusCode.OK);
        (await backToAvailable.Content.ReadFromJsonAsync<DriverResponse>())!.Status.Should().Be("Available");
    }

    [Fact]
    public async Task ChangeStatus_OnSoftDeletedDriver_ShouldReturn400BadRequest()
    {
        // Arrange: create and soft-delete driver
        var createResp = await _client.PostAsJsonAsync(
            "/api/v1/drivers",
            new CreateDriverRequest("Deleted Driver", "DL-STAT-DEL", FutureExpiry, null, null));
        var driver = await createResp.Content.ReadFromJsonAsync<DriverResponse>();

        await _client.DeleteAsync($"/api/v1/drivers/{driver!.Id}");

        // Act: try to reactivate via PATCH /status
        var patchResp = await _client.PatchAsJsonAsync(
            $"/api/v1/drivers/{driver.Id}/status",
            new ChangeDriverStatusRequest("Available"));

        // Assert
        patchResp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
