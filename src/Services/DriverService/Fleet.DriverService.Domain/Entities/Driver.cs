using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Events;
using Fleet.Shared.Domain;

namespace Fleet.DriverService.Domain.Entities;

/// <summary>
/// The Driver Aggregate Root enforces license validity, soft-delete lifecycle,
/// and strict operational availability state transitions.
/// </summary>
public class Driver : AggregateRoot, IAuditableEntity
{
    public Guid TenantId { get; private set; }
    public string FullName { get; private set; } = string.Empty;
    public string LicenseNumber { get; private set; } = string.Empty;
    public DateOnly LicenseExpiry { get; private set; }
    public string? Phone { get; private set; }
    public string? Email { get; private set; }
    public DriverStatus Status { get; private set; }
    public bool IsActive { get; private set; } = true;
    public string? CreatedBy { get; set; }
    public string? UpdatedBy { get; set; }

    // Private parameterless constructor for EF Core materialization
    private Driver() { }

    /// <summary>
    /// Factory method enforcing valid initial state (rejects expired licenses).
    /// </summary>
    public static Result<Driver> Create(
        Guid tenantId,
        string fullName,
        string licenseNumber,
        DateOnly licenseExpiry,
        string? phone,
        string? email)
    {
        if (licenseExpiry < DateOnly.FromDateTime(DateTime.UtcNow))
            return Result.Failure<Driver>("Cannot create driver with an expired license.");

        if (string.IsNullOrWhiteSpace(fullName))
            return Result.Failure<Driver>("Full name is required.");

        if (string.IsNullOrWhiteSpace(licenseNumber))
            return Result.Failure<Driver>("License number is required.");

        var driver = new Driver
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            FullName = fullName.Trim(),
            LicenseNumber = licenseNumber.Trim().ToUpperInvariant(),
            LicenseExpiry = licenseExpiry,
            Phone = phone?.Trim(),
            Email = email?.Trim(),
            Status = DriverStatus.Available,
            IsActive = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        driver.AddDomainEvent(new DriverCreatedEvent(driver.Id, tenantId));
        return Result.Success(driver);
    }

    /// <summary>
    /// Updates profile details. Allows updating an existing driver whose license has expired
    /// so admins can still update contact details or renew the license expiry date.
    /// </summary>
    public Result Update(
        string fullName,
        string licenseNumber,
        DateOnly licenseExpiry,
        string? phone,
        string? email)
    {
        if (!IsActive)
            return Result.Failure("Cannot modify an inactive driver.");

        if (string.IsNullOrWhiteSpace(fullName))
            return Result.Failure("Full name is required.");

        if (string.IsNullOrWhiteSpace(licenseNumber))
            return Result.Failure("License number is required.");

        FullName = fullName.Trim();
        LicenseNumber = licenseNumber.Trim().ToUpperInvariant();
        LicenseExpiry = licenseExpiry;
        Phone = phone?.Trim();
        Email = email?.Trim();
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new DriverUpdatedEvent(Id, TenantId));
        return Result.Success();
    }

    /// <summary>
    /// Transitions operational status using the strict state machine.
    /// </summary>
    public Result ChangeStatus(DriverStatus newStatus)
    {
        if (!IsActive)
            return Result.Failure("Cannot change status of an inactive driver.");

        if (!IsValidTransition(Status, newStatus))
            return Result.Failure($"Invalid status transition from {Status} to {newStatus}.");

        var previousStatus = Status;
        Status = newStatus;
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new DriverStatusChangedEvent(Id, TenantId, previousStatus, newStatus));
        return Result.Success();
    }

    /// <summary>
    /// Soft-deletes the driver profile, preventing further edits or status changes.
    /// </summary>
    public Result Deactivate()
    {
        if (!IsActive)
            return Result.Failure("Driver is already inactive.");

        IsActive = false;
        Status = DriverStatus.Unavailable;
        UpdatedAt = DateTimeOffset.UtcNow;

        AddDomainEvent(new DriverDeletedEvent(Id, TenantId));
        return Result.Success();
    }

    private static bool IsValidTransition(DriverStatus from, DriverStatus to) => (from, to) switch
    {
        (DriverStatus.Available, DriverStatus.OnTrip) => true,
        (DriverStatus.Available, DriverStatus.OffDuty) => true,
        (DriverStatus.Available, DriverStatus.Unavailable) => true,
        (DriverStatus.OnTrip, DriverStatus.Available) => true,
        (DriverStatus.OnTrip, DriverStatus.Unavailable) => true,
        (DriverStatus.OffDuty, DriverStatus.Available) => true,
        (DriverStatus.OffDuty, DriverStatus.Unavailable) => true,
        (DriverStatus.Unavailable, DriverStatus.Available) => true,
        _ => false
    };

    public bool IsLicenseValid() => LicenseExpiry >= DateOnly.FromDateTime(DateTime.UtcNow);

    public bool IsAvailable() => IsActive && Status == DriverStatus.Available && IsLicenseValid();
}
