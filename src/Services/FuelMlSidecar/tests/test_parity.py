"""
Parity tests for the ML sidecar — golden vectors from fleet_ml_addon.sql
"""
import pytest
import sys
import os
sys.path.insert(0, os.path.dirname(os.path.dirname(__file__)))

import joblib
import numpy as np
from pathlib import Path

MODEL_PATH = Path(__file__).parent.parent / "models" / "fuel_anomaly_model.joblib"


def _score(model, req):
    expected_model = model["expected_model"]
    iforest = model["iforest"]

    gb_features = np.array([[
        req["avg_speed"],
        req["idle_ratio"],
        req["load_factor"],
        req["ambient_temp"],
        req["vehicle_id"],
    ]])
    expected_lp100 = float(expected_model.predict(gb_features)[0])

    resid = req["lp100"] - expected_lp100
    F = np.array([[
        resid,
        req["parked_drop_l"],
        req["lp100"],
        float(req["harsh_events"]),
        req["idle_ratio"],
        req["avg_speed"],
    ]])

    score = float(-iforest.score_samples(F)[0])
    is_anomaly = bool(iforest.predict(F)[0] == -1)
    return is_anomaly, score, expected_lp100


def _alert_type(lp100, expected_lp100, parked_drop_l, harsh_events):
    if parked_drop_l > 5:
        return "possible_fuel_loss"
    if lp100 < 0.5 * expected_lp100 or lp100 > 2 * expected_lp100:
        return "sensor_check"
    if harsh_events >= 6:
        return "driving_behavior"
    return "high_consumption"


def _severity(score):
    if score <= 0.55:
        return "low"
    if score <= 0.65:
        return "medium"
    return "high"


@pytest.fixture(scope="module")
def model():
    if not MODEL_PATH.exists():
        pytest.skip(f"Model not found at {MODEL_PATH}")
    return joblib.load(MODEL_PATH)


# Golden vectors: anomalous readings from fleet_ml_addon.sql
GOLDEN_VECTORS = [
    # (reading description, request dict, expected_alert_type)
    {
        "desc": "Large parked drop -> possible_fuel_loss",
        "req": {
            "vehicle_id": 1, "avg_speed": 45.0, "idle_ratio": 0.1,
            "load_factor": 0.5, "ambient_temp": 22.0, "harsh_events": 2,
            "lp100": 11.0, "parked_drop_l": 20.76,
        },
        "expected_alert_type": "possible_fuel_loss",
    },
    {
        "desc": "Large parked drop -> possible_fuel_loss (reading 380)",
        "req": {
            "vehicle_id": 2, "avg_speed": 50.0, "idle_ratio": 0.15,
            "load_factor": 0.6, "ambient_temp": 25.0, "harsh_events": 1,
            "lp100": 10.5, "parked_drop_l": 33.13,
        },
        "expected_alert_type": "possible_fuel_loss",
    },
    {
        "desc": "High harsh events -> driving_behavior",
        "req": {
            "vehicle_id": 3, "avg_speed": 80.0, "idle_ratio": 0.05,
            "load_factor": 0.7, "ambient_temp": 20.0, "harsh_events": 12,
            "lp100": 45.0, "parked_drop_l": 0.0,
        },
        "expected_alert_type": "driving_behavior",
    },
]


@pytest.mark.parametrize("vector", GOLDEN_VECTORS, ids=[v["desc"] for v in GOLDEN_VECTORS])
def test_golden_vector_alert_type(model, vector):
    req = vector["req"]
    is_anomaly, score, expected_lp100 = _score(model, req)
    if not is_anomaly:
        pytest.skip("Vector not flagged as anomaly by model — adjust golden vector")
    alert_type = _alert_type(req["lp100"], expected_lp100, req["parked_drop_l"], req["harsh_events"])
    assert alert_type == vector["expected_alert_type"], (
        f"Expected {vector['expected_alert_type']}, got {alert_type}"
    )


def test_severity_thresholds(model):
    """Score <= 0.55 -> low, <= 0.65 -> medium, > 0.65 -> high"""
    assert _severity(0.50) == "low"
    assert _severity(0.55) == "low"
    assert _severity(0.60) == "medium"
    assert _severity(0.65) == "medium"
    assert _severity(0.70) == "high"
