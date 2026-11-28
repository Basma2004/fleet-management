namespace Fleet.TripService.Application.Clients;

public interface IVehicleServiceClient
{
    Task<VehicleInfo?> GetVehicleAsync(Guid vehicleId, Guid tenantId, CancellationToken ct = default);
}
