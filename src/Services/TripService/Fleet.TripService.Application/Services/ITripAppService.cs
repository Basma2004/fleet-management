using Fleet.Shared.Domain;
using Fleet.TripService.Application.DTOs;
using Fleet.TripService.Domain.Models;

namespace Fleet.TripService.Application.Services;

public interface ITripAppService
{
    Task<Result<TripResponse>> CreateAsync(Guid tenantId, CreateTripRequest request, string actorId, CancellationToken ct = default);
    Task<Result<TripResponse>> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default);
    Task<Result<PagedResult<TripResponse>>> GetAllAsync(Guid tenantId, TripFilter filter, PaginationParams pagination, CancellationToken ct = default);
    Task<Result<TripResponse>> AssignDriverAsync(Guid id, Guid tenantId, AssignDriverRequest request, string actorId, CancellationToken ct = default);
    Task<Result<TripResponse>> AssignVehicleAsync(Guid id, Guid tenantId, AssignVehicleRequest request, string actorId, CancellationToken ct = default);
    Task<Result<TripResponse>> StartAsync(Guid id, Guid tenantId, string actorId, CancellationToken ct = default);
    Task<Result<TripResponse>> CompleteAsync(Guid id, Guid tenantId, CompleteTripRequest? request, string actorId, CancellationToken ct = default);
    Task<Result<TripResponse>> CancelAsync(Guid id, Guid tenantId, CancelTripRequest? request, string actorId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<DriverSuggestionResponse>>> SuggestDriversAsync(Guid tripId, Guid tenantId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<TripConflictResponse>>> GetConflictsAsync(Guid driverId, DateTimeOffset from, DateTimeOffset to, Guid tenantId, CancellationToken ct = default);
}
