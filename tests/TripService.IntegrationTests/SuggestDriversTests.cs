using System.Net.Http.Json;
using Fleet.TripService.Application.Clients;
using Fleet.TripService.Application.DTOs;
using FluentAssertions;
using Moq;

namespace TripService.IntegrationTests;

[Collection("TripApi")]
public class SuggestDriversTests
{
    private readonly TripApiFactory _factory;

    public SuggestDriversTests(TripApiFactory factory)
    {
        _factory = factory;
        _factory.ResetDefaultMocks();
    }

    [Fact]
    public async Task SuggestDrivers_ReturnsRankedCandidates()
    {
        var tenantId = Guid.NewGuid();
        var client = _factory.CreateTenantClient(tenantId);
        var start = DateTimeOffset.UtcNow.AddHours(4);

        var driver1 = Guid.NewGuid();
        var driver2 = Guid.NewGuid();

        _factory.DriverClientMock
            .Setup(c => c.GetAvailableDriversAsync(tenantId, It.IsAny<DateTimeOffset>(), It.IsAny<DateTimeOffset>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new[]
            {
                new AvailableDriverInfo(driver1, "Driver One", "Available"),
                new AvailableDriverInfo(driver2, "Driver Two", "Available")
            });

        var createResp = await client.PostAsJsonAsync("/api/v1/trips", new CreateTripRequest(
            new LocationDto(40.7128, -74.0060), new LocationDto(40.7580, -73.9855), start, start.AddHours(2)));
        var trip = await createResp.Content.ReadFromJsonAsync<TripResponse>();
        ArgumentNullException.ThrowIfNull(trip);

        var suggestions = await client.GetFromJsonAsync<List<DriverSuggestionResponse>>(
            $"/api/v1/trips/{trip.Id}/suggest-drivers");

        ArgumentNullException.ThrowIfNull(suggestions);
        suggestions.Should().HaveCount(2);
        suggestions.Select(s => s.DriverId).Should().Contain([driver1, driver2]);
    }
}
