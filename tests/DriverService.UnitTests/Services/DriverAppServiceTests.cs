using FluentAssertions;
using Moq;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Services;
using Fleet.DriverService.Application.Validators;
using Fleet.DriverService.Domain.Entities;
using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Messaging;

namespace DriverService.UnitTests.Services;

public class DriverAppServiceTests
{
    private readonly Mock<IDriverRepository> _repositoryMock = new();
    private readonly Mock<IEventPublisher> _eventPublisherMock = new();
    private readonly DriverAppService _sut;
    private readonly Guid _tenantId = Guid.NewGuid();
    private static DateOnly FutureExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddYears(1));
    private static DateOnly PastExpiry => DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-5));

    public DriverAppServiceTests()
    {
        _sut = new DriverAppService(
            _repositoryMock.Object,
            _eventPublisherMock.Object,
            new CreateDriverRequestValidator(),
            new UpdateDriverRequestValidator(),
            new ChangeDriverStatusRequestValidator());
    }

    [Fact]
    public async Task CreateAsync_WhenRequestIsValidAndLicenseUnique_ShouldPersistAndPublishEvents()
    {
        // Arrange
        var request = new CreateDriverRequest(
            "Ahmed Hassan", "dl-1001", FutureExpiry, "+201001234567", "ahmed@fleet.com");

        _repositoryMock
            .Setup(r => r.IsLicenseUniqueAsync("DL-1001", _tenantId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _sut.CreateAsync(_tenantId, request, "admin-1", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.LicenseNumber.Should().Be("DL-1001");
        result.Value.Status.Should().Be("Available");
        result.Value.IsActive.Should().BeTrue();

        _repositoryMock.Verify(
            r => r.AddAsync(It.Is<Driver>(d => d.LicenseNumber == "DL-1001"), It.IsAny<CancellationToken>()),
            Times.Once);

        _eventPublisherMock.Verify(
            p => p.PublishAsync(
                It.Is<AuditEvent>(e => e.Action == "create" && e.ResourceType == "driver" && e.ActorId == "admin-1"),
                It.IsAny<CancellationToken>()),
            Times.Once);

        _eventPublisherMock.Verify(
            p => p.PublishAsync(
                It.Is<DriverCreated>(e => e.TenantId == _tenantId && e.FullName == "Ahmed Hassan"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task CreateAsync_WhenLicenseAlreadyExists_ShouldFailWithConflictMessage()
    {
        // Arrange
        var request = new CreateDriverRequest("Ahmed Hassan", "DL-DUP", FutureExpiry, null, null);

        _repositoryMock
            .Setup(r => r.IsLicenseUniqueAsync("DL-DUP", _tenantId, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // Act
        var result = await _sut.CreateAsync(_tenantId, request, "admin-1", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("already exists");

        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Driver>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisherMock.Verify(p => p.PublishAsync(It.IsAny<AuditEvent>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CreateAsync_WhenLicenseIsExpired_ShouldFailWithExpiredMessage()
    {
        // Arrange
        var request = new CreateDriverRequest("Expired Driver", "DL-EXP", PastExpiry, null, null);

        // Act
        var result = await _sut.CreateAsync(_tenantId, request, "admin-1", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("expired");
        _repositoryMock.Verify(r => r.AddAsync(It.IsAny<Driver>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UpdateAsync_WhenValid_ShouldUpdateAndPublishEvents()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Old Name", "DL-200", FutureExpiry, null, null).Value;
        var request = new UpdateDriverRequest("New Name", "DL-200", FutureExpiry.AddYears(1), "+201112223333", "new@fleet.com");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(driver.Id, _tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(driver);

        _repositoryMock
            .Setup(r => r.IsLicenseUniqueAsync("DL-200", _tenantId, driver.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _sut.UpdateAsync(driver.Id, _tenantId, request, "admin-2", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.FullName.Should().Be("New Name");
        result.Value.Email.Should().Be("new@fleet.com");

        _repositoryMock.Verify(r => r.UpdateAsync(driver, It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisherMock.Verify(
            p => p.PublishAsync(It.Is<DriverUpdated>(e => e.DriverId == driver.Id), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ChangeStatusAsync_WhenTransitionIsValid_ShouldPersistAndPublishStatusChangedEvent()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Mona Adel", "DL-300", FutureExpiry, null, null).Value;
        var request = new ChangeDriverStatusRequest("OnTrip");

        _repositoryMock
            .Setup(r => r.GetByIdAsync(driver.Id, _tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(driver);

        // Act
        var result = await _sut.ChangeStatusAsync(driver.Id, _tenantId, request, "dispatcher-1", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.Status.Should().Be("OnTrip");

        _repositoryMock.Verify(r => r.UpdateAsync(driver, It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisherMock.Verify(
            p => p.PublishAsync(
                It.Is<DriverStatusChanged>(e =>
                    e.DriverId == driver.Id &&
                    e.TenantId == _tenantId &&
                    e.PreviousStatus == "Available" &&
                    e.NewStatus == "OnTrip"),
                It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task ChangeStatusAsync_WhenTransitionIsInvalid_ShouldFailWithoutPersisting()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Mona Adel", "DL-301", FutureExpiry, null, null).Value;
        driver.ChangeStatus(DriverStatus.OffDuty);

        _repositoryMock
            .Setup(r => r.GetByIdAsync(driver.Id, _tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(driver);

        // Act: OffDuty → OnTrip is forbidden by our strict state machine
        var result = await _sut.ChangeStatusAsync(
            driver.Id, _tenantId, new ChangeDriverStatusRequest("OnTrip"), "dispatcher-1", CancellationToken.None);

        // Assert
        result.IsFailure.Should().BeTrue();
        result.Error.Should().Contain("Invalid status transition");
        _repositoryMock.Verify(r => r.UpdateAsync(It.IsAny<Driver>(), It.IsAny<CancellationToken>()), Times.Never);
        _eventPublisherMock.Verify(p => p.PublishAsync(It.IsAny<DriverStatusChanged>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task DeleteAsync_WhenActive_ShouldSoftDeleteAndPublishDriverDeleted()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Tarek Sami", "DL-400", FutureExpiry, null, null).Value;

        _repositoryMock
            .Setup(r => r.GetByIdAsync(driver.Id, _tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(driver);

        // Act
        var result = await _sut.DeleteAsync(driver.Id, _tenantId, "admin-1", CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        driver.IsActive.Should().BeFalse();
        driver.Status.Should().Be(DriverStatus.Unavailable);

        _repositoryMock.Verify(r => r.UpdateAsync(driver, It.IsAny<CancellationToken>()), Times.Once);
        _eventPublisherMock.Verify(
            p => p.PublishAsync(It.Is<DriverDeleted>(e => e.DriverId == driver.Id && e.TenantId == _tenantId), It.IsAny<CancellationToken>()),
            Times.Once);
    }

    [Fact]
    public async Task GetAvailableAsync_ShouldReturnAvailableDriversAndRejectInvalidWindow()
    {
        // Arrange
        var eligible = Driver.Create(_tenantId, "Eligible Driver", "DL-500", FutureExpiry, null, null).Value;
        var from = DateTimeOffset.UtcNow;
        var to = from.AddHours(4);

        _repositoryMock
            .Setup(r => r.GetAvailableDriversAsync(_tenantId, from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Driver> { eligible });

        // Act — valid window
        var okResult = await _sut.GetAvailableAsync(_tenantId, from, to, CancellationToken.None);

        // Assert
        okResult.IsSuccess.Should().BeTrue();
        okResult.Value.Should().ContainSingle(d => d.Id == eligible.Id && d.Status == "Available");

        // Act — invalid window (to <= from)
        var badResult = await _sut.GetAvailableAsync(_tenantId, to, from, CancellationToken.None);
        badResult.IsFailure.Should().BeTrue();
    }

    [Fact]
    public async Task CheckAvailabilityAsync_ShouldReturnDriverAvailabilitySnapshot()
    {
        // Arrange
        var driver = Driver.Create(_tenantId, "Internal Check", "DL-600", FutureExpiry, null, null).Value;

        _repositoryMock
            .Setup(r => r.GetByIdAsync(driver.Id, _tenantId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(driver);

        // Act
        var result = await _sut.CheckAvailabilityAsync(driver.Id, _tenantId, CancellationToken.None);

        // Assert
        result.IsSuccess.Should().BeTrue();
        result.Value.IsAvailable.Should().BeTrue();
        result.Value.IsLicenseValid.Should().BeTrue();
        result.Value.Status.Should().Be("Available");
    }
}
