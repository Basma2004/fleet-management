using Fleet.Shared.Domain;

namespace Fleet.FuelService.Domain.Entities;

/// <summary>
/// Maps integer OBD device vehicle IDs to platform UUIDs.
/// </summary>
public class VehicleIdMapping : BaseEntity
{
    public int DeviceVehicleId { get; private set; }
    public Guid TenantVehicleId { get; private set; }
    public Guid TenantId { get; private set; }

    private VehicleIdMapping() { }

    public static VehicleIdMapping Create(int deviceVehicleId, Guid tenantVehicleId, Guid tenantId)
        => new()
        {
            Id = Guid.NewGuid(),
            DeviceVehicleId = deviceVehicleId,
            TenantVehicleId = tenantVehicleId,
            TenantId = tenantId,
        };
}
