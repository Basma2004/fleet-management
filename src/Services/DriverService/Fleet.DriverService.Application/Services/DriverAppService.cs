using FluentValidation;
using Fleet.DriverService.Application.DTOs;
using Fleet.DriverService.Application.Mappings;
using Fleet.DriverService.Domain.Entities;
using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Models;
using Fleet.DriverService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using Fleet.Shared.Domain;
using Fleet.Shared.Messaging;

namespace Fleet.DriverService.Application.Services;

public class DriverAppService : IDriverAppService
{
    private readonly IDriverRepository _repository;
    private readonly IEventPublisher _eventPublisher;
    private readonly IValidator<CreateDriverRequest> _createValidator;
    private readonly IValidator<UpdateDriverRequest> _updateValidator;
    private readonly IValidator<ChangeDriverStatusRequest> _statusValidator;

    public DriverAppService(
        IDriverRepository repository,
        IEventPublisher eventPublisher,
        IValidator<CreateDriverRequest> createValidator,
        IValidator<UpdateDriverRequest> updateValidator,
        IValidator<ChangeDriverStatusRequest> statusValidator)
    {
        _repository = repository;
        _eventPublisher = eventPublisher;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _statusValidator = statusValidator;
    }

    public async Task<Result<DriverResponse>> CreateAsync(
        Guid tenantId,
        CreateDriverRequest request,
        string actorId,
        CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            // Keep general input errors (400) separate from the business rule for an expired license (422)
            var nonExpiryErrors = validation.Errors
                .Where(e => e.PropertyName != nameof(CreateDriverRequest.LicenseExpiry))
                .Select(e => e.ErrorMessage)
                .ToList();

            if (nonExpiryErrors.Count > 0)
                return Result.Failure<DriverResponse>(string.Join("; ", nonExpiryErrors));

            return Result.Failure<DriverResponse>(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var normalizedLicense = request.LicenseNumber.Trim().ToUpperInvariant();
        var isLicenseUnique = await _repository.IsLicenseUniqueAsync(normalizedLicense, tenantId, null, ct);
        if (!isLicenseUnique)
            return Result.Failure<DriverResponse>(
                $"A driver with license number '{normalizedLicense}' already exists for this tenant.");

        var driverResult = Driver.Create(
            tenantId,
            request.FullName,
            request.LicenseNumber,
            request.LicenseExpiry,
            request.Phone,
            request.Email);

        if (!driverResult.IsSuccess)
            return Result.Failure<DriverResponse>(driverResult.Error!);

        var driver = driverResult.Value;
        driver.CreatedBy = actorId;
        driver.UpdatedBy = actorId;

        await _repository.AddAsync(driver, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "create",
            ResourceType: "driver",
            ResourceId: driver.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null
        ), ct);

        await _eventPublisher.PublishAsync(new DriverCreated(
            DriverId: driver.Id,
            TenantId: tenantId,
            FullName: driver.FullName,
            LicenseExpiry: driver.LicenseExpiry,
            Timestamp: DateTimeOffset.UtcNow
        ), ct);

        return Result.Success(driver.ToResponse());
    }

    public async Task<Result<DriverResponse>> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct)
    {
        var driver = await _repository.GetByIdAsync(id, tenantId, ct);
        if (driver is null)
            return Result.Failure<DriverResponse>("Driver not found.");

        return Result.Success(driver.ToResponse());
    }

    public async Task<Result<PagedResult<DriverResponse>>> GetAllAsync(
        Guid tenantId,
        DriverFilter filter,
        PaginationParams pagination,
        CancellationToken ct)
    {
        var pagedDrivers = await _repository.GetAllAsync(tenantId, filter, pagination, ct);
        var dtos = pagedDrivers.Items.Select(d => d.ToResponse()).ToList();

        var result = new PagedResult<DriverResponse>(
            dtos,
            pagedDrivers.TotalCount,
            pagedDrivers.Page,
            pagedDrivers.PageSize);

        return Result.Success(result);
    }

    public async Task<Result<DriverResponse>> UpdateAsync(
        Guid id,
        Guid tenantId,
        UpdateDriverRequest request,
        string actorId,
        CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Result.Failure<DriverResponse>(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var driver = await _repository.GetByIdAsync(id, tenantId, ct);
        if (driver is null)
            return Result.Failure<DriverResponse>("Driver not found.");

        var normalizedLicense = request.LicenseNumber.Trim().ToUpperInvariant();
        var isLicenseUnique = await _repository.IsLicenseUniqueAsync(normalizedLicense, tenantId, driver.Id, ct);
        if (!isLicenseUnique)
            return Result.Failure<DriverResponse>(
                $"A driver with license number '{normalizedLicense}' already exists for this tenant.");

        var updateResult = driver.Update(
            request.FullName,
            request.LicenseNumber,
            request.LicenseExpiry,
            request.Phone,
            request.Email);

        if (!updateResult.IsSuccess)
            return Result.Failure<DriverResponse>(updateResult.Error!);

        driver.UpdatedBy = actorId;
        await _repository.UpdateAsync(driver, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "update",
            ResourceType: "driver",
            ResourceId: driver.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null
        ), ct);

        await _eventPublisher.PublishAsync(new DriverUpdated(
            DriverId: driver.Id,
            TenantId: tenantId,
            FullName: driver.FullName,
            LicenseExpiry: driver.LicenseExpiry,
            Timestamp: DateTimeOffset.UtcNow
        ), ct);

        return Result.Success(driver.ToResponse());
    }

    public async Task<Result> DeleteAsync(Guid id, Guid tenantId, string actorId, CancellationToken ct)
    {
        var driver = await _repository.GetByIdAsync(id, tenantId, ct);
        if (driver is null)
            return Result.Failure("Driver not found.");

        var deactivateResult = driver.Deactivate();
        if (!deactivateResult.IsSuccess)
            return deactivateResult;

        driver.UpdatedBy = actorId;
        await _repository.UpdateAsync(driver, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "delete",
            ResourceType: "driver",
            ResourceId: driver.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null
        ), ct);

        await _eventPublisher.PublishAsync(new DriverDeleted(
            DriverId: driver.Id,
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow
        ), ct);

        return Result.Success();
    }

    public async Task<Result<DriverResponse>> ChangeStatusAsync(
        Guid id,
        Guid tenantId,
        ChangeDriverStatusRequest request,
        string actorId,
        CancellationToken ct)
    {
        var validation = await _statusValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
            return Result.Failure<DriverResponse>(
                string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));

        var driver = await _repository.GetByIdAsync(id, tenantId, ct);
        if (driver is null)
            return Result.Failure<DriverResponse>("Driver not found.");

        var newStatus = Enum.Parse<DriverStatus>(request.Status, ignoreCase: true);
        var previousStatus = driver.Status;

        var statusResult = driver.ChangeStatus(newStatus);
        if (!statusResult.IsSuccess)
            return Result.Failure<DriverResponse>(statusResult.Error!);

        driver.UpdatedBy = actorId;
        await _repository.UpdateAsync(driver, ct);

        await _eventPublisher.PublishAsync(new AuditEvent(
            EventId: Guid.NewGuid(),
            ActorId: actorId,
            ActorType: "user",
            Action: "status_change",
            ResourceType: "driver",
            ResourceId: driver.Id.ToString(),
            TenantId: tenantId,
            Timestamp: DateTimeOffset.UtcNow,
            CorrelationId: null,
            Payload: new Dictionary<string, object?>
            {
                ["previousStatus"] = previousStatus.ToString(),
                ["newStatus"] = newStatus.ToString()
            }
        ), ct);

        await _eventPublisher.PublishAsync(new DriverStatusChanged(
            DriverId: driver.Id,
            TenantId: tenantId,
            PreviousStatus: previousStatus.ToString(),
            NewStatus: newStatus.ToString(),
            Timestamp: DateTimeOffset.UtcNow
        ), ct);

        return Result.Success(driver.ToResponse());
    }

    public async Task<Result<IReadOnlyList<AvailableDriverResponse>>> GetAvailableAsync(
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct)
    {
        if (to <= from)
            return Result.Failure<IReadOnlyList<AvailableDriverResponse>>(
                "The 'to' timestamp must be later than 'from'.");

        var drivers = await _repository.GetAvailableDriversAsync(tenantId, from, to, ct);
        IReadOnlyList<AvailableDriverResponse> response = drivers.Select(d => d.ToAvailableResponse()).ToList();

        return Result.Success(response);
    }

    public async Task<Result<DriverAvailabilityCheckResponse>> CheckAvailabilityAsync(
        Guid id,
        Guid tenantId,
        CancellationToken ct)
    {
        var driver = await _repository.GetByIdAsync(id, tenantId, ct);
        if (driver is null)
            return Result.Failure<DriverAvailabilityCheckResponse>("Driver not found.");

        var response = new DriverAvailabilityCheckResponse(
            IsAvailable: driver.IsAvailable(),
            IsLicenseValid: driver.IsLicenseValid(),
            Status: driver.Status.ToString());

        return Result.Success(response);
    }
}
