namespace Fleet.TripService.Application.Clients;

public interface IGpsServiceClient
{
    Task<VehiclePositionInfo?> GetVehiclePositionAsync(Guid vehicleId, CancellationToken ct = default);
    Task<decimal?> GetDistanceAsync(Guid vehicleId, DateTimeOffset from, DateTimeOffset to, CancellationToken ct = default);
}
