# Phase 6 — Fuel & OBD Service: Run These Commands

> [!IMPORTANT]
> Run these commands **in order** in your PowerShell terminal from `C:\fleet-management`.

---

## Step 1 — Copy the ML model artifact

```powershell
Copy-Item .\fuel_anomaly_model.joblib .\src\Services\FuelMlSidecar\models\fuel_anomaly_model.joblib
```

---

## Step 2 — Build the entire solution

```powershell
dotnet build FleetManagement.sln
```

> [!NOTE]
> Fix any build errors before continuing. Common issues and fixes are listed at the bottom of this doc.

---

## Step 3 — Run Unit Tests

```powershell
dotnet test tests/FuelService.UnitTests/FuelService.UnitTests.csproj --verbosity normal
```

---

## Step 4 — Run Integration Tests

```powershell
dotnet test tests/FuelService.IntegrationTests/FuelService.IntegrationTests.csproj --verbosity normal
```

---

## Step 5 — Generate EF Core Migration (if needed)

> [!TIP]
> The initial migration file was hand-crafted and checked in. If EF complains about a missing snapshot, run this to regenerate:

```powershell
dotnet ef migrations add InitialFuelSchema `
    --project src/Services/FuelService/Fleet.FuelService.Infrastructure `
    --startup-project src/Services/FuelService/Fleet.FuelService.Api `
    --output-dir Persistence/Migrations `
    --context FuelDbContext
```

---

## Step 6 — Start Docker Compose (from the deploy directory)

```powershell
cd deploy
docker compose up -d --build fuel-ml-sidecar fuel-service
cd ..
```

---

## Step 7 — Verify running services

```powershell
# Fuel service Swagger
Start-Process "http://localhost:5105/swagger"

# ML sidecar health
Invoke-RestMethod http://localhost:8001/health
```

---

## Step 8 — Run Python sidecar parity tests (optional)

```powershell
cd src/Services/FuelMlSidecar
pip install -r requirements.txt
pytest tests/test_parity.py -v
cd ../../../
```

---

## Step 9 — Commit and push to GitHub

```powershell
git add .
git commit -m "feat(fuel-service): Phase 6 — Fuel & OBD Monitoring Service with ML anomaly detection

- Python FastAPI sidecar (iforest_v1) at port 8001
- RuleBasedAnomalyDetector (rule-v1) in C#
- MlAnomalyDetector in shadow mode (Ml:WriteAlerts=false)
- Alert lifecycle: new -> under_review -> confirmed | dismissed
- Batch OBD ingestion endpoint (POST /api/v1/obd/readings, max 500, 207 Multi-Status)
- Alert cooldown deduplication per (vehicle_id, alert_type, model_version)
- Polly retry + circuit breaker for ML sidecar calls
- EF Core migrations for fleet_fuel database
- Unit tests: RuleBasedDetector, MlDetector, AlertLifecycle
- Integration tests: BatchIngestion, AlertLifecycle, ShadowMode
- Docker Compose: fuel-service (5105) + fuel-ml-sidecar (8001)"

git push origin main
```

---

## Common Build Error Fixes

| Error | Fix |
|-------|-----|
| `CS0246: AggregateRoot<int>` not found | Already fixed — uses non-generic `AggregateRoot` |
| `CS0246: Entity<Guid>` not found | Already fixed — uses `BaseEntity` |
| `NU1605` package downgrade | Remove explicit `Microsoft.Extensions.*` version pins |
| `CA1859` Polly concrete type | Already using `AsyncRetryPolicy<>` and `AsyncCircuitBreakerPolicy<>` |
| Migration snapshot mismatch | Delete `Migrations/` folder and re-run `dotnet ef migrations add` |
| `MQTTnet` namespace not found | Ensure `MQTTnet` version 4.3.7.1207 is installed |
