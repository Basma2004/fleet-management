using System.Net;
using System.Net.Http.Json;
using Fleet.FuelService.Api.Controllers;
using Fleet.Shared.Auth;
using FluentAssertions;

namespace FuelService.IntegrationTests;

public class FuelSecurityTests : IClassFixture<FuelApiFactory>
{
    private readonly FuelApiFactory _factory;

    public FuelSecurityTests(FuelApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task PublicEndpoints_WithoutJwt_Return401()
    {
        using var anonClient = _factory.CreateClient();

        var alertsResp = await anonClient.GetAsync("/api/v1/fuel/alerts");
        alertsResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var ingestResp = await anonClient.PostAsJsonAsync("/api/v1/obd/readings", Array.Empty<IngestObdReadingRequest>());
        ingestResp.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task HealthEndpoint_WithoutJwt_Returns200AndSecurityHeaders()
    {
        using var anonClient = _factory.CreateClient();

        var response = await anonClient.GetAsync("/health");
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Headers.GetValues("X-Content-Type-Options").Should().Contain("nosniff");
        response.Headers.GetValues("X-Frame-Options").Should().Contain("DENY");
        response.Headers.GetValues("Content-Security-Policy").Should().Contain("default-src 'none'; frame-ancestors 'none'");
    }

    [Fact]
    public async Task DriverRole_UpdatingAlertStatus_Returns403()
    {
        var tenantId = Guid.NewGuid();
        using var driverClient = _factory.CreateAuthenticatedClient(tenantId, role: Roles.Driver);

        var response = await driverClient.PatchAsJsonAsync(
            "/api/v1/fuel/alerts/1/status",
            new Fleet.FuelService.Api.Controllers.UpdateStatusRequest("start_review"));

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CrossTenantAlertAccess_Returns404()
    {
        var tenantA = Guid.NewGuid();
        var tenantB = Guid.NewGuid();
        var vehicleA = Guid.NewGuid();

        using var clientA = _factory.CreateAuthenticatedClient(tenantA, role: Roles.SystemAdmin);
        using var clientB = _factory.CreateAuthenticatedClient(tenantB, role: Roles.SystemAdmin);

        var ingestRequest = new IngestObdReadingRequest(
            ReadingId: 9101,
            TenantVehicleId: vehicleA,
            DeviceVehicleId: null,
            Ts: DateTimeOffset.UtcNow,
            DistanceKm: 100,
            AvgSpeed: 60,
            IdleRatio: 0.1,
            LoadFactor: 0.5,
            AmbientTemp: 20,
            HarshEvents: 0,
            Lp100: 10.0,
            ParkedDropL: 25.0,
            FuelUsedL: 10.0);

        var ingestResp = await clientA.PostAsJsonAsync("/api/v1/obd/readings", new[] { ingestRequest });
        ingestResp.StatusCode.Should().Be(HttpStatusCode.MultiStatus);
        var body = await ingestResp.Content.ReadFromJsonAsync<Fleet.FuelService.Api.Controllers.BatchIngestionResponse>();
        var alertId = body!.Results[0].AlertIds.First();

        // Tenant B cannot update status of Tenant A's alert
        var patchStatus = await clientB.PatchAsJsonAsync(
            $"/api/v1/fuel/alerts/{alertId}/status",
            new Fleet.FuelService.Api.Controllers.UpdateStatusRequest("start_review"));
        patchStatus.StatusCode.Should().Be(HttpStatusCode.NotFound);

        // Tenant B cannot update note of Tenant A's alert
        var patchNote = await clientB.PatchAsJsonAsync(
            $"/api/v1/fuel/alerts/{alertId}/note",
            new UpdateNoteRequest("Tampered note"));
        patchNote.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
