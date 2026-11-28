using Fleet.GpsTrackingService.Domain.Entities;
using Fleet.Shared.Messaging.Outbox;
using Microsoft.EntityFrameworkCore;

namespace Fleet.GpsTrackingService.Infrastructure.Persistence;

public class GpsDbContext : DbContext
{
    public GpsDbContext(DbContextOptions<GpsDbContext> options) : base(options)
    {
    }

    public DbSet<VehiclePosition> VehiclePositions => Set<VehiclePosition>();
    public DbSet<Geofence> Geofences => Set<Geofence>();
    public DbSet<VehicleGeofenceState> VehicleGeofenceStates => Set<VehicleGeofenceState>();
    public DbSet<OutboxMessage> OutboxMessages => Set<OutboxMessage>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasPostgresExtension("postgis");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(GpsDbContext).Assembly);
    }
}
