using Fleet.GpsTrackingService.Application.DTOs;
using Fleet.GpsTrackingService.Domain.Repositories;
using Fleet.Shared.Domain;

namespace Fleet.GpsTrackingService.Application.Services;

public class GpsQueryService : IGpsQueryService
{
    private static readonly TimeSpan MaxTrackRange = TimeSpan.FromDays(7);
    private const double MaxNearbyRadiusMeters = 50_000.0;

    private readonly IGpsPingRepository _pingRepository;
    private readonly IVehiclePositionRepository _positionRepository;

    public GpsQueryService(
        IGpsPingRepository pingRepository,
        IVehiclePositionRepository positionRepository)
    {
        _pingRepository = pingRepository;
        _positionRepository = positionRepository;
    }

    public async Task<Result<VehicleLocationResponse>> GetLatestLocationAsync(
        Guid vehicleId,
        CancellationToken ct = default)
    {
        var position = await _positionRepository.GetLatestAsync(vehicleId, ct);
        if (position is null)
            return Result.Failure<VehicleLocationResponse>("Vehicle location not found.");

        return Result.Success(new VehicleLocationResponse(
            position.Lat,
            position.Lon,
            position.SpeedKph,
            position.Heading,
            position.Ignition,
            position.LastUpdated,
            position.IsStale));
    }

    public async Task<Result<VehicleLocationResponse>> GetLatestLocationAsync(
        Guid vehicleId,
        Guid tenantId,
        CancellationToken ct = default)
    {
        var position = await _positionRepository.GetLatestForTenantAsync(vehicleId, tenantId, ct);
        if (position is null)
            return Result.Failure<VehicleLocationResponse>("Vehicle location not found.");

        return Result.Success(new VehicleLocationResponse(
            position.Lat,
            position.Lon,
            position.SpeedKph,
            position.Heading,
            position.Ignition,
            position.LastUpdated,
            position.IsStale));
    }

    public async Task<Result<PagedResult<TrackPointResponse>>> GetTrackAsync(
        Guid vehicleId,
        Guid tenantId,
        DateTimeOffset from,
        DateTimeOffset to,
        PaginationParams pagination,
        CancellationToken ct = default)
    {
        if (from >= to)
            return Result.Failure<PagedResult<TrackPointResponse>>("The 'from' timestamp must be earlier than 'to'.");

        if (to - from > MaxTrackRange)
            return Result.Failure<PagedResult<TrackPointResponse>>("Track query range cannot exceed 7 days.");

        var pings = await _pingRepository.GetTrackAsync(vehicleId, tenantId, from, to, pagination, ct);
        var totalCount = await _pingRepository.GetTrackCountAsync(vehicleId, tenantId, from, to, ct);

        var items = pings
            .Select(p => new TrackPointResponse(p.Time, p.Lat, p.Lon, p.SpeedKph, p.Heading))
            .ToList();

        return Result.Success(new PagedResult<TrackPointResponse>(
            items,
            totalCount,
            pagination.Page,
            pagination.PageSize));
    }

    public async Task<Result<IReadOnlyList<NearbyVehicleResponse>>> GetNearbyVehiclesAsync(
        double lat,
        double lon,
        double radiusMeters,
        Guid tenantId,
        CancellationToken ct = default)
    {
        if (lat is < -90.0 or > 90.0)
            return Result.Failure<IReadOnlyList<NearbyVehicleResponse>>("Latitude must be between -90 and 90.");

        if (lon is < -180.0 or > 180.0)
            return Result.Failure<IReadOnlyList<NearbyVehicleResponse>>("Longitude must be between -180 and 180.");

        if (radiusMeters <= 0 || radiusMeters > MaxNearbyRadiusMeters)
            return Result.Failure<IReadOnlyList<NearbyVehicleResponse>>("Radius must be greater than 0 and at most 50000 meters.");

        var nearby = await _positionRepository.GetNearbyAsync(lat, lon, radiusMeters, tenantId, ct);

        IReadOnlyList<NearbyVehicleResponse> response = nearby
            .Select(v => new NearbyVehicleResponse(
                v.VehicleId,
                v.Lat,
                v.Lon,
                v.DistanceMeters,
                v.SpeedKph,
                v.LastUpdated))
            .ToList();

        return Result.Success(response);
    }

    public async Task<Result<VehicleDistanceResponse>> GetDistanceAsync(
        Guid vehicleId,
        DateTimeOffset from,
        DateTimeOffset to,
        CancellationToken ct = default)
    {
        if (from >= to)
            return Result.Failure<VehicleDistanceResponse>("The 'from' timestamp must be earlier than 'to'.");

        var result = await _pingRepository.GetDistanceAsync(vehicleId, from, to, ct);

        return Result.Success(new VehicleDistanceResponse(
            vehicleId,
            result.DistanceKm,
            result.Method,
            from,
            to));
    }
}
