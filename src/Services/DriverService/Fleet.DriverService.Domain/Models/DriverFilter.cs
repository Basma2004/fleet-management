using Fleet.DriverService.Domain.Enums;

namespace Fleet.DriverService.Domain.Models;

public record DriverFilter(
    DriverStatus? Status = null,
    string? FullName = null
);
