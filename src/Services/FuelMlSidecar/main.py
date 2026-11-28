"""
Fuel & OBD ML Anomaly Detection Sidecar
FastAPI service wrapping fuel_anomaly_model.joblib
"""
from __future__ import annotations

import os
import logging
from pathlib import Path
from typing import Optional

import joblib
import numpy as np
from fastapi import FastAPI, HTTPException
from pydantic import BaseModel, Field

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)

MODEL_PATH = Path(os.getenv("MODEL_PATH", "models/fuel_anomaly_model.joblib"))
MODEL_VERSION = "iforest_v1"

# Load model at startup
_model: Optional[dict] = None


def get_model() -> dict:
    global _model
    if _model is None:
        raise RuntimeError("Model not loaded")
    return _model


app = FastAPI(title="Fuel ML Sidecar", version="1.0.0")


@app.on_event("startup")
async def startup_event() -> None:
    global _model
    logger.info("Loading model from %s", MODEL_PATH)
    _model = joblib.load(MODEL_PATH)
    logger.info("Model loaded. Version: %s", _model.get("version", "unknown"))


class PredictRequest(BaseModel):
    vehicle_id: int = Field(..., description="Integer OBD device vehicle ID")
    avg_speed: float
    idle_ratio: float
    load_factor: float
    ambient_temp: float
    harsh_events: int
    lp100: float
    parked_drop_l: float
    fuel_used_l: Optional[float] = None
    distance_km: Optional[float] = None


class PredictResponse(BaseModel):
    is_anomaly: bool
    alert_type: Optional[str] = None  # possible_fuel_loss | high_consumption | driving_behavior | sensor_check
    severity: Optional[str] = None    # low | medium | high
    anomaly_score: float
    expected_lp100: float
    model_version: str
    note: Optional[str] = None


def _determine_alert_type(lp100: float, expected_lp100: float, parked_drop_l: float, harsh_events: int) -> str:
    if parked_drop_l > 5:
        return "possible_fuel_loss"
    if lp100 < 0.5 * expected_lp100 or lp100 > 2 * expected_lp100:
        return "sensor_check"
    if harsh_events >= 6:
        return "driving_behavior"
    return "high_consumption"


def _determine_severity(score: float) -> str:
    if score <= 0.55:
        return "low"
    if score <= 0.65:
        return "medium"
    return "high"


@app.post("/predict", response_model=PredictResponse)
async def predict(req: PredictRequest) -> PredictResponse:
    model = get_model()
    expected_model = model["expected_model"]
    iforest = model["iforest"]

    # Step 1: predict expected lp100
    gb_features = np.array([[
        req.avg_speed,
        req.idle_ratio,
        req.load_factor,
        req.ambient_temp,
        req.vehicle_id,
    ]])
    expected_lp100: float = float(expected_model.predict(gb_features)[0])

    # Step 2: build IsolationForest features
    resid = req.lp100 - expected_lp100
    F = np.array([[
        resid,
        req.parked_drop_l,
        req.lp100,
        float(req.harsh_events),
        req.idle_ratio,
        req.avg_speed,
    ]])

    # Step 3: score
    score: float = float(-iforest.score_samples(F)[0])
    is_anomaly: bool = bool(iforest.predict(F)[0] == -1)

    if not is_anomaly:
        return PredictResponse(
            is_anomaly=False,
            anomaly_score=score,
            expected_lp100=expected_lp100,
            model_version=MODEL_VERSION,
        )

    alert_type = _determine_alert_type(req.lp100, expected_lp100, req.parked_drop_l, req.harsh_events)
    severity = _determine_severity(score)

    note_map = {
        "possible_fuel_loss": f"Parked fuel drop of {req.parked_drop_l:.2f}L detected — please inspect the vehicle.",
        "sensor_check": f"Fuel consumption ratio {req.lp100:.1f} vs expected {expected_lp100:.1f} L/100km — sensor inspection recommended.",
        "driving_behavior": f"Harsh events count {req.harsh_events} — driving behaviour inspection recommended.",
        "high_consumption": f"Fuel consumption {req.lp100:.1f} L/100km exceeds expected {expected_lp100:.1f} — inspection recommended.",
    }

    return PredictResponse(
        is_anomaly=True,
        alert_type=alert_type,
        severity=severity,
        anomaly_score=score,
        expected_lp100=expected_lp100,
        model_version=MODEL_VERSION,
        note=note_map.get(alert_type),
    )


@app.get("/health")
async def health() -> dict:
    model = _model
    if model is None:
        raise HTTPException(status_code=503, detail="Model not loaded")
    return {"status": "ok", "model_version": MODEL_VERSION}
