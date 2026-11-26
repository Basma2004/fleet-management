namespace Fleet.TripService.Application.Clients;

public interface IDriverServiceClient
{
    Task<DriverAvailabilityInfo?> GetDriverAvailabilityAsync(Guid driverId, Guid tenantId, CancellationToken ct = default);
    Task<IReadOnlyList<AvailableDriverInfo>> GetAvailableDriversAsync(Guid tenantId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
