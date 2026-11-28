using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fleet.GpsTrackingService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddGpsPingsHypertable : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                CREATE EXTENSION IF NOT EXISTS postgis;
                CREATE EXTENSION IF NOT EXISTS timescaledb;

                CREATE TABLE IF NOT EXISTS gps_pings (
                    time         TIMESTAMPTZ NOT NULL,
                    vehicle_id   UUID NOT NULL,
                    tenant_id    UUID NOT NULL,
                    lat          DOUBLE PRECISION NOT NULL,
                    lon          DOUBLE PRECISION NOT NULL,
                    speed_kph    REAL,
                    heading      REAL,
                    ignition     BOOLEAN,
                    odometer_km  REAL,
                    message_id   UUID NOT NULL,
                    location     GEOGRAPHY(POINT, 4326),
                    CONSTRAINT uq_gps_pings_message_time UNIQUE (message_id, time)
                );

                SELECT create_hypertable('gps_pings', 'time', if_not_exists => TRUE);

                CREATE INDEX IF NOT EXISTS idx_gps_pings_vehicle_time ON gps_pings (vehicle_id, time DESC);
                CREATE INDEX IF NOT EXISTS idx_gps_pings_tenant       ON gps_pings (tenant_id, time DESC);
                CREATE INDEX IF NOT EXISTS idx_gps_pings_message_id   ON gps_pings (message_id);
                """);
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP TABLE IF EXISTS gps_pings;");
        }
    }
}
