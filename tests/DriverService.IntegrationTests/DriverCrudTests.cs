using System.Net;
using System.Net.Http.Json;
using FluentAssertions;
using Fleet.DriverService.Application.DTOs;
using Fleet.Shared.Domain;

namespace DriverService.IntegrationTests;

[Collection("DriverApi")]
public class DriverCrudTests
{
    private readonly HttpClient _client;
    private readonly Guid _tenantId = Guid.NewGuid();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));

    public DriverCrudTests(DriverApiFactory factory)
    {
        _client = factory.CreateClient();
        _client.DefaultRequestHeaders.Add("X-Tenant-ID", _tenantId.ToString());
    }

    [Fact]
    public async Task DriverCrudLifecycle_ShouldCreateGetUpdateAndSoftDeleteSuccessfully()
    {
        // 1. Create Driver (POST)
        var createRequest = new CreateDriverRequest(
            FullName: "Ahmed Hassan",
            LicenseNumber: "dl-crud-001",
            LicenseExpiry: FutureExpiry,
            Phone: "+201001234567",
            Email: "ahmed@fleet.com");

        var createResponse = await _client.PostAsJsonAsync("/api/v1/drivers", createRequest);
        createResponse.StatusCode.Should().Be(HttpStatusCode.Created);

        var created = await createResponse.Content.ReadFromJsonAsync<DriverResponse>();
        created.Should().NotBeNull();
        created!.LicenseNumber.Should().Be("DL-CRUD-001");
        created.Status.Should().Be("Available");
        created.IsActive.Should().BeTrue();
        created.IsLicenseValid.Should().BeTrue();

        // 2. Get Driver by ID (GET)
        var getResponse = await _client.GetAsync($"/api/v1/drivers/{created.Id}");
        getResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var fetched = await getResponse.Content.ReadFromJsonAsync<DriverResponse>();
        fetched!.FullName.Should().Be("Ahmed Hassan");

        // 3. Update Driver (PUT)
        var updateRequest = new UpdateDriverRequest(
            FullName: "Ahmed Hassan Updated",
            LicenseNumber: "DL-CRUD-001",
            LicenseExpiry: FutureExpiry.AddYears(1),
            Phone: "+201112223333",
            Email: "ahmed.new@fleet.com");

        var updateResponse = await _client.PutAsJsonAsync($"/api/v1/drivers/{created.Id}", updateRequest);
        updateResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var updated = await updateResponse.Content.ReadFromJsonAsync<DriverResponse>();
        updated!.FullName.Should().Be("Ahmed Hassan Updated");
        updated.Email.Should().Be("ahmed.new@fleet.com");

        // 4. Soft Delete Driver (DELETE)
        var deleteResponse = await _client.DeleteAsync($"/api/v1/drivers/{created.Id}");
        deleteResponse.StatusCode.Should().Be(HttpStatusCode.NoContent);

        // Verify GET /{id} still returns the record marked inactive + Unavailable
        var verifyResponse = await _client.GetAsync($"/api/v1/drivers/{created.Id}");
        verifyResponse.StatusCode.Should().Be(HttpStatusCode.OK);
        var deleted = await verifyResponse.Content.ReadFromJsonAsync<DriverResponse>();
        deleted!.IsActive.Should().BeFalse();
        deleted.Status.Should().Be("Unavailable");

        // Verify soft-deleted driver is hidden from GET /api/v1/drivers list
        var listResponse = await _client.GetAsync("/api/v1/drivers?page=1&pageSize=20");
        var list = await listResponse.Content.ReadFromJsonAsync<PagedResult<DriverResponse>>();
        list!.Items.Should().NotContain(d => d.Id == created.Id);
    }

    [Fact]
    public async Task Create_WithExpiredLicense_ShouldReturn422UnprocessableEntity()
    {
        var expiredRequest = new CreateDriverRequest(
            FullName: "Expired Driver",
            LicenseNumber: "DL-EXPIRED-422",
            LicenseExpiry: DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2)),
            Phone: null,
            Email: null);

        var response = await _client.PostAsJsonAsync("/api/v1/drivers", expiredRequest);
        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task GetAll_ShouldSupportPaginationAndFullNameFilter()
    {
        // Arrange: create 3 drivers
        await _client.PostAsJsonAsync("/api/v1/drivers", new CreateDriverRequest("Mona Adel", "DL-PG-1", FutureExpiry, null, null));
        await _client.PostAsJsonAsync("/api/v1/drivers", new CreateDriverRequest("Mona Ibrahim", "DL-PG-2", FutureExpiry, null, null));
        await _client.PostAsJsonAsync("/api/v1/drivers", new CreateDriverRequest("Karim Nabil", "DL-PG-3", FutureExpiry, null, null));

        // Act: filter by partial name (case-insensitive ILIKE) + pageSize=1
        var response = await _client.GetAsync("/api/v1/drivers?fullName=mona&page=1&pageSize=1");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var paged = await response.Content.ReadFromJsonAsync<PagedResult<DriverResponse>>();
        paged.Should().NotBeNull();
        paged!.TotalCount.Should().Be(2);
        paged.Items.Should().HaveCount(1);
        paged.Items[0].FullName.Should().Contain("Mona");
    }
}
