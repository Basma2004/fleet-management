using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.GpsTrackingService.Domain.Repositories;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Repositories;

public class GeofenceRepository : IGeofenceRepository
{
    private const int Wgs84Srid = 4326;
    private readonly GpsDbContext _context;

    public GeofenceRepository(GpsDbContext context)
    {
        _context = context;
    }

    public async Task<Geofence?> GetByIdAsync(Guid id, Guid tenantId, CancellationToken ct = default)
    {
        return await _context.Geofences
            .FirstOrDefaultAsync(g => g.Id == id && g.TenantId == tenantId, ct);
    }

    public async Task<IReadOnlyList<Geofence>> GetActiveByTenantAsync(Guid tenantId, CancellationToken ct = default)
    {
        return await _context.Geofences
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && g.Active)
            .OrderBy(g => g.Name)
            .ToListAsync(ct);
    }

    public async Task AddAsync(Geofence geofence, CancellationToken ct = default)
    {
        await _context.Geofences.AddAsync(geofence, ct);
        await _context.SaveChangesAsync(ct);
    }

    public async Task UpdateAsync(Geofence geofence, CancellationToken ct = default)
    {
        _context.Geofences.Update(geofence);
        await _context.SaveChangesAsync(ct);
    }

    public async Task<IReadOnlyList<Geofence>> GetGeofencesContainingPointAsync(
        Guid tenantId,
        double lat,
        double lon,
        CancellationToken ct = default)
    {
        var point = new Point(lon, lat) { SRID = Wgs84Srid };

        return await _context.Geofences
            .AsNoTracking()
            .Where(g => g.TenantId == tenantId && g.Active && g.Boundary.Covers(point))
            .ToListAsync(ct);
    }
}
