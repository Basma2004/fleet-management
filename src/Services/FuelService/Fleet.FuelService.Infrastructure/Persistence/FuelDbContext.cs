using Fleet.FuelService.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Fleet.FuelService.Infrastructure.Persistence;

public sealed class FuelDbContext : DbContext
{
    public FuelDbContext(DbContextOptions<FuelDbContext> options) : base(options) { }

    public DbSet<ObdReading> ObdReadings => Set<ObdReading>();
    public DbSet<FuelAlert> FuelAlerts => Set<FuelAlert>();
    public DbSet<VehicleIdMapping> VehicleIdMappings => Set<VehicleIdMapping>();
    public DbSet<MlInferenceLog> MlInferenceLogs => Set<MlInferenceLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(FuelDbContext).Assembly);
        base.OnModelCreating(modelBuilder);
    }
}
