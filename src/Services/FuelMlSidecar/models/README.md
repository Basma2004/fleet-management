# Fuel ML Sidecar Models

Place `fuel_anomaly_model.joblib` in this directory before building the Docker image.

The file is tracked in git-lfs or should be copied from the project root:

```powershell
Copy-Item .\fuel_anomaly_model.joblib .\src\Services\FuelMlSidecar\models\fuel_anomaly_model.joblib
```

## Model Details

| Property | Value |
|----------|-------|
| Version | `iforest_v1` |
| Type | GradientBoostingRegressor + IsolationForest pipeline |
| Expected features | `avg_speed, idle_ratio, load_factor, ambient_temp, vehicle_id` |
| IsolationForest features | `resid, parked, lp100, harsh, idle, speed` |
| Anomaly flag | `iforest.predict(F) == -1` |
| Score | `-iforest.score_samples(F)` |
| Severity | `score ≤ 0.55` → low, `≤ 0.65` → medium, `> 0.65` → high |
