using Fleet.FuelService.Domain.Entities;
using Fleet.FuelService.Domain.Repositories;
using Microsoft.Extensions.Logging;

namespace Fleet.FuelService.Application.Services;

public sealed class FuelAlertService
{
    private readonly IFuelAlertRepository _alerts;
    private readonly ILogger<FuelAlertService> _logger;

    public FuelAlertService(IFuelAlertRepository alerts, ILogger<FuelAlertService> logger)
    {
        _alerts = alerts;
        _logger = logger;
    }

    public async Task<FuelAlert> StartReviewAsync(int alertId, string reviewerId, CancellationToken ct = default)
    {
        var alert = await GetOrThrowAsync(alertId, ct);
        alert.StartReview(reviewerId);
        await _alerts.SaveChangesAsync(ct);
        return alert;
    }

    public async Task<FuelAlert> ConfirmAsync(int alertId, string? note, string reviewerId, CancellationToken ct = default)
    {
        var alert = await GetOrThrowAsync(alertId, ct);
        alert.Confirm(note, reviewerId);
        await _alerts.SaveChangesAsync(ct);
        return alert;
    }

    public async Task<FuelAlert> DismissAsync(int alertId, string? note, string reviewerId, CancellationToken ct = default)
    {
        var alert = await GetOrThrowAsync(alertId, ct);
        alert.Dismiss(note, reviewerId);
        await _alerts.SaveChangesAsync(ct);
        return alert;
    }

    public async Task<FuelAlert> UpdateNoteAsync(int alertId, string note, CancellationToken ct = default)
    {
        var alert = await GetOrThrowAsync(alertId, ct);
        alert.UpdateNote(note);
        await _alerts.SaveChangesAsync(ct);
        return alert;
    }

    public async Task<IReadOnlyList<FuelAlert>> GetByVehicleAsync(Guid tenantVehicleId, int page, int pageSize, CancellationToken ct = default)
        => await _alerts.GetByVehicleAsync(tenantVehicleId, page, pageSize, ct);

    public async Task<IReadOnlyList<FuelAlert>> GetByTenantAsync(Guid tenantId, int page, int pageSize, CancellationToken ct = default)
        => await _alerts.GetByTenantAsync(tenantId, page, pageSize, ct);

    private async Task<FuelAlert> GetOrThrowAsync(int alertId, CancellationToken ct)
    {
        var alert = await _alerts.GetByIdAsync(alertId, ct);
        if (alert is null)
            throw new KeyNotFoundException($"FuelAlert {alertId} not found.");
        return alert;
    }
}
