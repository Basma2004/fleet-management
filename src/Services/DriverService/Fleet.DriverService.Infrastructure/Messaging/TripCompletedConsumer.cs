using Fleet.DriverService.Domain.Enums;
using Fleet.DriverService.Domain.Repositories;
using Fleet.Shared.Contracts.IntegrationEvents;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Fleet.DriverService.Infrastructure.Messaging;

public class TripCompletedConsumer : IConsumer<TripCompleted>
{
    private readonly IDriverRepository _driverRepository;
    private readonly ILogger<TripCompletedConsumer> _logger;

    public TripCompletedConsumer(
        IDriverRepository driverRepository,
        ILogger<TripCompletedConsumer> logger)
    {
        _driverRepository = driverRepository;
        _logger = logger;
    }

    public async Task Consume(ConsumeContext<TripCompleted> context)
    {
        var msg = context.Message;
        var ct = context.CancellationToken;

        // AutoRecorded trips may not have an assigned driver
        if (!msg.DriverId.HasValue)
            return;

        var driver = await _driverRepository.GetByIdAsync(msg.DriverId.Value, msg.TenantId, ct);
        if (driver is null)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Driver {DriverId} not found when processing TripCompleted for trip {TripId}",
                    msg.DriverId, msg.TripId);
            return;
        }

        // Idempotency guard: only return OnTrip drivers back to Available
        if (driver.Status != DriverStatus.OnTrip)
            return;

        var result = driver.ChangeStatus(DriverStatus.Available);
        if (!result.IsSuccess)
        {
            if (_logger.IsEnabled(LogLevel.Warning))
                _logger.LogWarning("Could not transition driver {DriverId} back to Available: {Error}",
                    msg.DriverId, result.Error);
            return;
        }

        driver.UpdatedBy = "system";
        await _driverRepository.UpdateAsync(driver, ct);

        if (_logger.IsEnabled(LogLevel.Information))
            _logger.LogInformation("Driver {DriverId} returned to Available after trip {TripId} completed",
                msg.DriverId, msg.TripId);
    }
}
