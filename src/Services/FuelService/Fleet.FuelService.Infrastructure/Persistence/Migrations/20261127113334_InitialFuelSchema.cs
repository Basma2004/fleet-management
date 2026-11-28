using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Fleet.FuelService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialFuelSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "fuel_alerts",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    tenant_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_vehicle_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reading_id = table.Column<int>(type: "integer", nullable: false),
                    detected_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    alert_type = table.Column<string>(type: "text", nullable: false),
                    severity = table.Column<string>(type: "text", nullable: false),
                    anomaly_score = table.Column<double>(type: "double precision", nullable: false),
                    observed_lp100 = table.Column<double>(type: "double precision", nullable: false),
                    expected_lp100 = table.Column<double>(type: "double precision", nullable: false),
                    parked_drop_l = table.Column<double>(type: "double precision", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    note = table.Column<string>(type: "text", nullable: true),
                    model_version = table.Column<string>(type: "text", nullable: false),
                    reviewed_by = table.Column<string>(type: "text", nullable: true),
                    reviewed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fuel_alerts", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "ml_inference_log",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    reading_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_version = table.Column<string>(type: "text", nullable: false),
                    is_anomaly = table.Column<bool>(type: "boolean", nullable: false),
                    alert_type = table.Column<string>(type: "text", nullable: true),
                    severity = table.Column<string>(type: "text", nullable: true),
                    anomaly_score = table.Column<double>(type: "double precision", nullable: false),
                    expected_lp100 = table.Column<double>(type: "double precision", nullable: false),
                    alert_written = table.Column<bool>(type: "boolean", nullable: false),
                    inferred_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    error_message = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ml_inference_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "obd_readings",
                columns: table => new
                {
                    reading_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_vehicle_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ts = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    distance_km = table.Column<double>(type: "double precision", nullable: false),
                    avg_speed = table.Column<double>(type: "double precision", nullable: false),
                    idle_ratio = table.Column<double>(type: "double precision", nullable: false),
                    load_factor = table.Column<double>(type: "double precision", nullable: false),
                    ambient_temp = table.Column<double>(type: "double precision", nullable: false),
                    harsh_events = table.Column<int>(type: "integer", nullable: false),
                    lp100 = table.Column<double>(type: "double precision", nullable: false),
                    parked_drop_l = table.Column<double>(type: "double precision", nullable: false),
                    fuel_used_l = table.Column<double>(type: "double precision", nullable: false),
                    is_processed = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    ingested_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_obd_readings", x => x.reading_id);
                });

            migrationBuilder.CreateTable(
                name: "vehicle_id_mappings",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    device_vehicle_id = table.Column<int>(type: "integer", nullable: false),
                    tenant_vehicle_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_vehicle_id_mappings", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_vehicle_id_mappings_tenant_vehicle_id",
                table: "vehicle_id_mappings",
                column: "tenant_vehicle_id",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "fuel_alerts");

            migrationBuilder.DropTable(
                name: "ml_inference_log");

            migrationBuilder.DropTable(
                name: "obd_readings");

            migrationBuilder.DropTable(
                name: "vehicle_id_mappings");
        }
    }
}
