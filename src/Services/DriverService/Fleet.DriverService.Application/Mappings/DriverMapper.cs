using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Domain.Entities;

namespace Fleet.DriverService.Application.Mappings;

public static class DriverMapper
{
    public static DriverResponse ToResponse(this Driver driver)
    {
        return new DriverResponse(
            driver.Id,
            driver.TenantId,
            driver.FullName,
            driver.LicenseNumber,
            driver.LicenseExpiry,
            driver.Phone,
            driver.Email,
            driver.Status.ToString(),
            driver.IsActive,
            driver.IsLicenseValid(),
            driver.CreatedAt,
            driver.UpdatedAt
        );
    }

    public static AvailableDriverResponse ToAvailableResponse(this Driver driver)
    {
        return new AvailableDriverResponse(
            driver.Id,
            driver.FullName,
            driver.Status.ToString(),
            driver.LicenseExpiry
        );
    }
}
