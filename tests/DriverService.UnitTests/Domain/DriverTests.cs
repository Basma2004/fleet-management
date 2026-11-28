using FluentAssertions;
using Fleet.DriverService.Domain.Entities;
using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Events;

namespace DriverService.UnitTests.Domain;

public class DriverTests
{
    private readonly Guid _tenantId = Guid.NewGuid();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(2));
    private static DateOnly PastExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-1));

    [Fact]
    public void Create_WithValidData_ShouldInitializeCorrectlyAndEmitCreatedEvent()
    {
        // Act
        var result = Driver.Create(
            _tenantId,
            "  Ahmed Hassan  ",
            " dl-12345 ",
            FutureExpiry,
            "+201001234567",
            "ahmed@fleet.com");

        // Assert
        result.IsSuccess.Should().BeTrue();
        var driver = result.Value;
        driver.TenantId.Should().Be(_tenantId);
        driver.FullName.Should().Be("Ahmed Hassan");
        driver.LicenseNumber.Should().Be("DL-12345");
        driver.LicenseExpiry.Should().Be(FutureExpiry);
        driver.Status.Should().Be(DriverStatus.Available);
        driver.IsActive.Should().BeTrue();
        driver.IsLicenseValid().Should().BeTrue();
        driver.IsAvailable().Should().BeTrue();

        driver.DomainEvents.Should().ContainSingle(e => e is DriverCreatedEvent)
            .Which.Should().BeOfType<DriverCreatedEvent>()
            .Which.DriverId.Should().Be(driver.Id);
    }

    [Fact]
    public void Create_WithExpiredLicense_ShouldFail()
    {
        // Act
        var result = Driver.Create(
            _tenantId,
            "Expired Driver",
            "DL-EXPIRED",
            PastExpiry,
            null,
            null);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("expired");
    }

    [Theory]
    [InlineData(DriverStatus.Available, DriverStatus.OnTrip)]
    [InlineData(DriverStatus.Available, DriverStatus.OffDuty)]
    [InlineData(DriverStatus.Available, DriverStatus.Unavailable)]
    [InlineData(DriverStatus.OnTrip, DriverStatus.Available)]
    [InlineData(DriverStatus.OnTrip, DriverStatus.Unavailable)]
    [InlineData(DriverStatus.OffDuty, DriverStatus.Available)]
    [InlineData(DriverStatus.OffDuty, DriverStatus.Unavailable)]
    [InlineData(DriverStatus.Unavailable, DriverStatus.Available)]
    public void ChangeStatus_WithValidTransition_ShouldSucceedAndEmitEvent(
        DriverStatus initialStatus,
        DriverStatus targetStatus)
    {
        // Arrange
        var driver = CreateDriverInStatus(initialStatus);
        driver.ClearDomainEvents();

        // Act
        var result = driver.ChangeStatus(targetStatus);

        // Assert
        result.IsSuccess.Should().BeTrue();
        driver.Status.Should().Be(targetStatus);
        driver.DomainEvents.Should().ContainSingle(e => e is DriverStatusChangedEvent)
            .Which.Should().BeOfType<DriverStatusChangedEvent>()
            .Which.Should().BeEquivalentTo(new
            {
                DriverId = driver.Id,
                TenantId = _tenantId,
                PreviousStatus = initialStatus,
                NewStatus = targetStatus
            });
    }

    [Theory]
    [InlineData(DriverStatus.Available, DriverStatus.Available)]
    [InlineData(DriverStatus.OnTrip, DriverStatus.OnTrip)]
    [InlineData(DriverStatus.OnTrip, DriverStatus.OffDuty)]
    [InlineData(DriverStatus.OffDuty, DriverStatus.OffDuty)]
    [InlineData(DriverStatus.OffDuty, DriverStatus.OnTrip)]
    [InlineData(DriverStatus.Unavailable, DriverStatus.Unavailable)]
    [InlineData(DriverStatus.Unavailable, DriverStatus.OnTrip)]
    [InlineData(DriverStatus.Unavailable, DriverStatus.OffDuty)]
    public void ChangeStatus_WithInvalidTransition_ShouldFailAndKeepCurrentStatus(
        DriverStatus initialStatus,
        DriverStatus targetStatus)
    {
        // Arrange
        var driver = CreateDriverInStatus(initialStatus);
        driver.ClearDomainEvents();

        // Act
        var result = driver.ChangeStatus(targetStatus);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Invalid status transition");
        driver.Status.Should().Be(initialStatus);
        driver.DomainEvents.Should().BeEmpty();
    }

    [Fact]
    public void Deactivate_ShouldSoftDeleteAndBlockFutureUpdatesOrStatusChanges()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Sara Ali", "DL-555", FutureExpiry, null, null).Value;
        driver.ClearDomainEvents();

        // Act
        var deactivateResult = driver.Deactivate();

        // Assert
        deactivateResult.IsSuccess.Should().BeTrue();
        driver.IsActive.Should().BeFalse();
        driver.Status.Should().Be(DriverStatus.Unavailable);
        driver.IsAvailable().Should().BeFalse();
        driver.DomainEvents.Should().ContainSingle(e => e is DriverDeletedEvent);

        // Subsequent operations must fail
        driver.ChangeStatus(DriverStatus.Available).IsFailure.Should().BeTrue();
        driver.Update("Sara Updated", "DL-555", FutureExpiry, null, null).IsFailure.Should().BeTrue();
        driver.Deactivate().IsFailure.Should().BeTrue();
    }

    [Fact]
    public void IsAvailable_ShouldRequireActiveStatusAvailableAndValidLicense()
    {
        // Arrange: valid active available driver
        var driver = Driver.Create(_tenantId, "Omar Nabil", "DL-777", FutureExpiry, null, null).Value;
        driver.IsAvailable().Should().BeTrue();

        // Case 1: Status is OnTrip → not available
        driver.ChangeStatus(DriverStatus.OnTrip);
        driver.IsAvailable().Should().BeFalse();

        // Case 2: Back to Available, but license expires → not available
        driver.ChangeStatus(DriverStatus.Available);
        driver.Update("Omar Nabil", "DL-777", PastExpiry, null, null).IsSuccess.Should().BeTrue();
        driver.IsLicenseValid().Should().BeFalse();
        driver.IsAvailable().Should().BeFalse();
    }

    private Driver CreateDriverInStatus(DriverStatus desiredStatus)
    {
        var driver = Driver.Create(_tenantId, "Test Driver", "DL-STATE", FutureExpiry, null, null).Value;
        if (desiredStatus != DriverStatus.Available)
        {
            driver.ChangeStatus(desiredStatus).IsSuccess.Should().BeTrue();
        }
        return driver;
    }
}
