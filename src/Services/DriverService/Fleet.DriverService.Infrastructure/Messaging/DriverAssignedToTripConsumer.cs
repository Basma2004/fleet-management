using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Fleet.DriverService.Infrastructure.Messaging;

public class DriverAssignedToTripConsumer : IConsumer<DriverAssignedToTrip>
{
    private readonly IDriverRepository _driverRepository;
    private readonly ILogger<DriverAssignedToTripConsumer> _logger;

    public DriverAssignedToTripConsumer(
        IDriverRepository driverRepository,
        ILogger<DriverAssignedToTripConsumer> logger)
    {
        _driverRepository = driverRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<DriverAssignedToTrip> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        var driver = await _driverRepository.GetByIdAsync(msg.DriverId, msg.TenantId, ct);
        if (driver is null)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Driver {DriverId} not found when processing DriverAssignedToTrip for trip {TripId}",
                    msg.DriverId, msg.TripId);
            return;
        }

        // Idempotency guard for redelivered messages
        if (driver.Status == DriverStatus.OnTrip)
            return;

        var result = driver.ChangeStatus(DriverStatus.OnTrip);
        if (!result.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Could not transition driver {DriverId} to OnTrip: {Error}",
                    msg.DriverId, result.Error);
            return;
        }

        driver.UpdatedBy = "system";
        await _driverRepository.UpdateAsync(driver, ct);

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("Driver {DriverId} transitioned to OnTrip for trip {TripId}",
                msg.DriverId, msg.TripId);
    }
}
