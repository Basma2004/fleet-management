using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Fleet.DriverService.Application.DTOs;

namespace DriverService.IntegrationTests;

[Collection("DriverApi")]
public class DuplicateLicenseTests
{
    private readonly DriverApiFactory _factory;
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));

    public DuplicateLicenseTests(DriverApiFactory factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task Create_WithDuplicateLicenseInSameTenant_ShouldReturn409Conflict()
    {
        // Arrange
        var tenantId = Guid.NewGuid();
        using var client = _factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-Tenant-ID", tenantId.ToString());

        var first = new CreateDriverRequest("Driver One", "DL-UNIQUE-99", FutureExpiry, null, null);
        var duplicate = new CreateDriverRequest("Driver Two", "dl-unique-99", FutureExpiry, null, null);

        // Act
        var firstResp = await client.PostAsJsonAsync("/api/v1/drivers", first);
        var duplicateResp = await client.PostAsJsonAsync("/api/v1/drivers", duplicate);

        // Assert
        firstResp.StatusCode.Should().Be(HttpStatusCode.Created);
        duplicateResp.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_WithSameLicenseInDifferentTenant_ShouldSucceed()
    {
        // Arrange: two different tenants
        using var tenantAClient = _factory.CreateClient();
        tenantAClient.DefaultRequestHeaders.Add("X-Tenant-ID", Guid.NewGuid().ToString());

        using var tenantBClient = _factory.CreateClient();
        tenantBClient.DefaultRequestHeaders.Add("X-Tenant-ID", Guid.NewGuid().ToString());

        var request = new CreateDriverRequest("Shared License Driver", "DL-MULTI-TENANT", FutureExpiry, null, null);

        // Act
        var respA = await tenantAClient.PostAsJsonAsync("/api/v1/drivers", request);
        var respB = await tenantBClient.PostAsJsonAsync("/api/v1/drivers", request);

        // Assert: license uniqueness is scoped per tenant
        respA.StatusCode.Should().Be(HttpStatusCode.Created);
        respB.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}
