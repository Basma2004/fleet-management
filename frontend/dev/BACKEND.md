# Running MeelTech on the real backend

The dashboard can show **live data** from the backend
([Basma2004/fleet-management](https://github.com/Basma2004/fleet-management), cloned next to this folder as
`..\fleet-management`) or the built-in **demo data**. A switch in the top bar flips between them.

## Quick start

**Double-click `Grad_project\start-backend.cmd`** (Docker Desktop must say "Engine running").
It starts the backend, waits until all services answer, seeds the demo fleet (skips what exists), opens the
simulator in its own window (keep it open) and opens the dashboard.

Or from this folder (`MeelTech-frontend-v5`):

| Command | What it does |
|---|---|
| `npm run backend` | start the whole backend (all compose files, correct paths) |
| `npm run backend:build` | same, rebuilding the images (first run, or after pulling backend changes) |
| `npm run backend:stop` | stop and remove the backend containers (data is kept in the Docker volume) |
| `npm run backend:logs` | follow the backend logs |
| `npm run seed` | add the demo fleet (safe to repeat) |
| `npm run simulate` | keep vehicles moving (leave it running) |

> Don't start it with `docker compose -f deploy/docker-compose.yml up -d` alone: that file only has
> Postgres, RabbitMQ and Mosquitto. The services are in `docker-compose.override.yml`, and the Fuel service
> needs this repo's `dev/docker-compose.ml-alerts.yml`. `npm run backend` passes all three.

## 1. Start the backend (Docker Desktop must be running)

```powershell
npm run backend          # from MeelTech-frontend-v5; equivalent to:
cd ..\fleet-management\deploy
docker compose -f docker-compose.yml -f docker-compose.override.yml -f ..\..\MeelTech-frontend-v5\dev\docker-compose.ml-alerts.yml up -d --build
```

The first build takes ~10 minutes (it downloads the .NET SDK and NuGet packages); later starts take seconds.
The third `-f` file lives in this repo (`dev/`). It only turns the AI model's shadow mode off
(`Ml__WriteAlerts=true`), so **iforest_v1** alerts are stored next to **rule-v1** alerts. This needs the two
Fuel service fixes that are applied (uncommitted) in the local `..\fleet-management` copy, see "Backend bugs".

Check it's up:

| Service | Swagger | Port |
|---|---|---|
| Vehicle | http://localhost:5101/swagger | 5101 |
| Driver | http://localhost:5102/swagger | 5102 |
| GPS tracking | http://localhost:5103/swagger | 5103 |
| Trip | http://localhost:5104/swagger | 5104 |
| Fuel & OBD (AI alerts) | http://localhost:5105/swagger | 5105 |
| ML sidecar (internal) | http://localhost:8001/health | 8001 |

Stop it with `docker compose -f docker-compose.yml -f docker-compose.override.yml down` (add `-v` to wipe the database).

## 2. Seed it

The backend starts empty (no seed data, no simulator). From this folder:

```powershell
npm run seed
```

Creates the same fleet as the demo: 12 vehicles, 9 drivers, 8 trips in progress (assign driver + vehicle, start),
GPS pings along each route (published over MQTT through the `fleet-mosquitto` container), 5 service records and
OBD readings, including five anomalous ones that the rule engine and the AI model flag:

| Vehicle | Reading | Expected alert |
|---|---|---|
| QTA 5567 | 12.6 L lost while parked | Possible fuel loss |
| CAI 4478 | 19.6 L/100 km, ~1.6× expected | High consumption |
| RBN 1290 | 9 harsh events | Driving behaviour |
| QTA 4821 | 7 harsh events at 92 km/h | Driving behaviour |
| GZA 8890 | 4.1 L/100 km, far below expected | Sensor check |

Running it again is safe: existing plates, names, trips and readings are skipped.

To keep vehicles moving (every 3 s; a normal OBD reading per vehicle every minute):

```powershell
npm run simulate
```

### Demo trigger

```powershell
npm run demo:fuel-drop                    # picks a truck without a fuel-loss alert in the last 4 h
npm run demo:fuel-drop -- "RBN 6602"      # a specific truck
npm run demo:fuel-drop -- "RBN 6602" --consumption   # plus a high-consumption trip
```

Sends OBD readings through `POST /api/v1/obd/readings` and prints the alerts created, with the model that
raised each one (rule-v1 / iforest_v1). The dashboard shows a toast and the new alert within ~10 s.
The backend won't repeat the same alert type for the same truck within 4 h (cooldown).

### Road routes

Routes on the map and in the simulator follow the streets using OSRM (`VITE_OSRM_URL` for the dashboard,
`OSRM_URL` for the scripts; default the public demo server `https://router.project-osrm.org`, which is fine
for development and demos only: it is rate-limited and has no uptime guarantee). Each route is requested once
and cached (browser localStorage; `dev/.osrm-cache.json` for the scripts). For production, self-host OSRM
(Docker image `osrm/osrm-backend` with an Egypt extract) or use a keyed routing provider.
If OSRM can't be reached, straight lines are drawn instead.

## 3. Switch the dashboard to live data

- `npm run dev`, open http://localhost:5173.
- Click the **System status** pill in the top bar (shows **Live API 6/6**, **Demo data** or **Demo data (API offline)**).
  The panel lists Frontend → Vite proxy → the 5 services → AI model → PostgreSQL/RabbitMQ/MQTT, each UP/DOWN with its
  response time (each part's `/health`, every 10 s), the last GPS fix and last alert, a **Show data sources** switch
  (highlights the "API · … :port" tag on every widget) and the **Live API / Demo data** switch (remembered in the browser).
- If the backend can't be reached it shows **Demo data (API offline)** (amber) with the demo data and retries every 15 s.
- Alerts are tagged with the detector: **AI model · Isolation Forest (iforest_v1)** (mint) or **Rule engine (rule-v1)**
  (grey). A toast announces alerts that arrive while the dashboard is open.
- Start-up default: `VITE_DATA_SOURCE=api|mock` in `.env.local` (also `VITE_TENANT_ID`, default `11111111-1111-1111-1111-111111111111`).

The frontend calls the services through the Vite dev proxy (`vite.config.ts`): `/svc/vehicle → :5101`, `/svc/driver → :5102`,
`/svc/gps → :5103`, `/svc/trip → :5104`, `/svc/fuel → :5105` (only the Fuel service sends CORS headers). Live data refreshes every 5 s.

Code: `src/api/client.ts` (fetch + `X-Tenant-ID`), `src/api/dto.ts` (raw backend shapes), `src/api/adapters.ts`
(backend → app types, loader, review workflow), `src/api/DataProvider.tsx` (polling, switch, fallback).

## What is live and what is still demo data

**Live from the backend**

- Vehicles: plate, VIN, make/model/year/type, lifecycle (Active / Maintenance / Retired), odometer, engine hours.
- Position and motion status from GPS: offline if the last fix is older than 5 min, moving above 5 km/h, idle with ignition on, else parked. GPS speed.
- Trips in progress: origin → destination, start, planned end (shown as ETA), the GPS track so far drawn on the map, progress from the current position. Driver ↔ vehicle comes from the active trip (the backend has no other link).
- Drivers: name, licence number and expiry, phone, status.
- AI alerts: type, severity, anomaly score, observed vs expected L/100 km, parked drop, model (rule-v1 / iforest_v1), status. **Review works for real**: Start review / Confirm / False positive call `PATCH /fuel/alerts/{id}/status` (the UI starts the review first, because the backend only confirms or dismisses an alert that is under review).
- Service records (maintenance history).
- Counts and KPIs computed from those: vehicles on the road, status breakdown, open high-severity alerts.

**Still demo data (marked "SAMPLE DATA" / "sample" in the UI), and why**

| What | Why |
|---|---|
| RPM, coolant, fuel level, battery, engine load, fault codes (DTC) | The backend's "OBD reading" is a trip summary (distance, average speed, L/100 km, harsh events…). Raw OBD-II PIDs are not stored and there is no `GET /telemetry/latest`. |
| Driver risk score, risk trend, behaviour events (overspeed, harsh braking, high RPM, idle) | AI team's driver model has no endpoint yet. Real drivers get the demo values when the name matches. |
| Driver photos | No photo field; demo portraits are reused when the name matches, otherwise initials. |
| Fuel used per day / week, fuel efficiency, utilization, cost per km, daily km chart, past trips table | No fuel or trip summary endpoints. |
| Kind of driving-behaviour alert (overspeed / braking / RPM) | The backend only has `DrivingBehavior`. |
| Cargo, trip stops | Not in `TripResponse`. |
| Odometer at last service, service schedule, fuel type, registration date | Not in the vehicle API. |
| Users & roles, security log, audit log, login | No identity service yet (no auth enforced). |

## Backend bugs found

Bugs 1, 2 and 6 are **fixed in the local copy `..\fleet-management` (not committed, not pushed)**, so they can
be reviewed and sent to the backend repo. FuelService unit tests after the fixes: **21 passed, 0 failed**
(`dotnet test tests/FuelService.UnitTests`, run in the `dotnet/sdk:9.0` container). `git diff --stat` there:

```
 .../Controllers/ObdReadingsController.cs                 |  9 +++++++--
 .../FuelService/Fleet.FuelService.Api/Dockerfile         |  2 +-
 .../DependencyInjection.cs                               |  8 ++++++++
 .../Detectors/MlAnomalyDetector.cs                       |  3 ++-
 .../Mqtt/ObdMqttConsumer.cs                              |  7 +++++--
 .../Repositories/FuelRepositories.cs                     | 16 ++++++++++------
 6 files changed, 33 insertions(+), 12 deletions(-)
```

See the full change with `git diff` in `fleet-management`. If that copy is reset to the original backend
code, the Fuel service no longer builds and AI alerts are not stored again.

1. **Fuel service image couldn't be built** (FIXED locally). `src/Services/FuelService/Fleet.FuelService.Api/Dockerfile`
   started the build stage with `FROM python:3.12-slim` (no `AS build`, no .NET SDK), so `COPY --from=build` failed.
   Fix: `FROM mcr.microsoft.com/dotnet/sdk:9.0 AS build`, like the other services.
2. **`Ml__WriteAlerts` had no effect** (FIXED locally). `ObdReadingsController` and `ObdMqttConsumer` passed
   `FuelServiceConfigDefaults.Default` (`MlWriteAlerts: false`) to `ObdIngestionService`, which decides from that, not from
   `MlOptions`. So iforest_v1 alerts were never stored, whatever the setting.
   Fix: `DependencyInjection` registers one `FuelServiceConfig` built from the defaults plus `IOptions<MlOptions>`
   (`Ml__Enabled`, `Ml__WriteAlerts`), and both callers get it injected. Also fixed: in `MlOptions` the `SidecarUrl`
   property was inside the comment on the `WriteAlerts` line.
3. **OBD over MQTT is never consumed.** `ObdMqttConsumer` exists but is not registered as a hosted service, so
   `fleet/{tenant}/vehicle/{id}/obd` messages are ignored. Only `POST /api/v1/obd/readings` works (the seed uses it).
6. **Alert cooldown ignored the alert type** (FIXED locally). `FuelAlertRepository.GetLatestCooldownAlertAsync` received
   the alert type but didn't filter on it, so any alert from the same model on a vehicle in the last 4 h suppressed every
   other type (e.g. a sensor-check alert blocked a later possible-fuel-loss alert). Fix: also filter on `AlertType`.
7. **Reviewing an alert overwrites the detector's note.** `FuelAlert.Confirm/Dismiss(note)` store the reviewer's note in the
   same `Note` field, so the original "why" text is lost after review. Not fixed in the backend (the UI rebuilds the reason
   from the alert's values and shows the review note separately). Suggested fix: a separate `ReviewNote` column.
8. **PR #1 (cyber team, "API_SECURITY") doesn't build** and is not used here. Its 11 security files (JWT auth,
   authorization policies, CORS, rate limiting, security headers, exception handler, Kestrel limits) were added in a
   stray `files (1)/` folder at the repo root instead of `src/Services/VehicleService/Fleet.VehicleService.Api/`, and its
   only change to a real file leaves merge leftovers in `src/BuildingBlocks/Fleet.Shared.Observability/Fleet.Shared.Observability.csproj`
   (`dotnet build` → `MSB4067: The element <#text> beneath element <ItemGroup> is unrecognized`), which breaks every service.
   To use it: remove the stray lines from that csproj, move the files into the Vehicle service, and decide how the
   dashboard will log in (JWT) before turning auth on.
4. Minor: `GET /api/v1/fuel/alerts` returns the raw EF entity (enums as numbers, no paging metadata), unlike the other
   services' `PagedResult`.
