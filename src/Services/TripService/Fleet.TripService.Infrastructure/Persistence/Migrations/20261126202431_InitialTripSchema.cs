using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Fleet.TripService.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialTripSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "outbox_messages",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    event_type = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    payload = table.Column<string>(type: "text", nullable: false),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    processed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    error = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_outbox_messages", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "trips",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tenant_id = table.Column<Guid>(type: "uuid", nullable: false),
                    trip_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false, defaultValue: "Scheduled"),
                    planned_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    planned_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actual_start = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    actual_end = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    driver_id = table.Column<Guid>(type: "uuid", nullable: true),
                    vehicle_id = table.Column<Guid>(type: "uuid", nullable: true),
                    required_vehicle_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    distance_km = table.Column<decimal>(type: "numeric(12,3)", precision: 12, scale: 3, nullable: true),
                    duration_minutes = table.Column<int>(type: "integer", nullable: true),
                    created_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    updated_by = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    stationary_since = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    last_ignition_state = table.Column<bool>(type: "boolean", nullable: true),
                    created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    destination = table.Column<string>(type: "jsonb", nullable: false),
                    origin = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_trips", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_unprocessed",
                table: "outbox_messages",
                column: "processed_at",
                filter: "processed_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "ix_trips_driver_window",
                table: "trips",
                columns: new[] { "driver_id", "planned_start", "planned_end" });

            migrationBuilder.CreateIndex(
                name: "ix_trips_tenant_status",
                table: "trips",
                columns: new[] { "tenant_id", "status" });

            migrationBuilder.CreateIndex(
                name: "ix_trips_vehicle_active",
                table: "trips",
                columns: new[] { "vehicle_id", "tenant_id", "status" },
                filter: "status = 'InProgress'");

            migrationBuilder.CreateIndex(
                name: "ix_trips_vehicle_window",
                table: "trips",
                columns: new[] { "vehicle_id", "planned_start", "planned_end" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "outbox_messages");

            migrationBuilder.DropTable(
                name: "trips");
        }
    }
}
