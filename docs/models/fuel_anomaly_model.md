# Fuel & OBD Monitoring Service — Model Card

## Model: `fuel_anomaly_model.joblib` (`iforest_v1`)

### Purpose
Detect fuel anomalies from OBD-II telemetry. All alerts are **inspection signals** only — never a theft verdict. Neutral wording is enforced in all alert notes.

### Model Structure
The `.joblib` dictionary contains two components:

| Key | Type | Purpose |
|-----|------|---------|
| `expected_model` | `GradientBoostingRegressor` | Predicts expected fuel consumption (`expected_lp100`) |
| `iforest` | `IsolationForest` | Scores residual anomalies |
| `features_expected` | list | Feature names for GBR |
| `version` | str | `'iforest_v1'` |

### Scoring Pipeline

```
Step 1: expected_lp100 = GBR.predict([avg_speed, idle_ratio, load_factor, ambient_temp, vehicle_id])
Step 2: resid = lp100 - expected_lp100
Step 3: F = [resid, parked_drop_l, lp100, harsh_events, idle_ratio, avg_speed]
Step 4: score = -iforest.score_samples(F)
Step 5: flagged = (iforest.predict(F) == -1)
```

### Alert Type Mapping

| Condition | Alert Type |
|-----------|-----------|
| `parked_drop_l > 5` | `possible_fuel_loss` |
| `lp100 < 0.5 * expected` or `> 2 * expected` | `sensor_check` |
| `harsh_events >= 6` | `driving_behavior` |
| else | `high_consumption` |

### Severity Thresholds

| Score | Severity |
|-------|----------|
| `≤ 0.55` | low |
| `≤ 0.65` | medium |
| `> 0.65` | high |

### Neutral Wording Policy
All alert notes use inspection language:
- ✅ "please inspect the vehicle"
- ✅ "sensor inspection recommended"
- ✅ "driving behaviour inspection recommended"
- ❌ Never: "theft", "stolen", "tampered"

### Shadow Mode Default
`Ml:WriteAlerts=false` by default — ML inferences are logged to `ml_inference_log` but no `fuel_alerts` rows are created. Set `Ml:WriteAlerts=true` after validating model performance.

### Database Isolation
- Database: `fleet_fuel` (separate from other services)
- No foreign key references to `public.vehicles` table
- `vehicle_id` in `obd_readings` = integer OBD device ID
- `tenant_vehicle_id` = platform UUID (mapped via `vehicle_id_mappings` table)

### Training Data
Synthetic OBD dataset: 4,744 rows from `fleet_ml_addon.sql`

### Evaluation
See `ml_eval.model_evaluations` table (read-only admin endpoint: `GET /api/v1/fuel/eval/models`).
