"""
Fuel & OBD ML Anomaly Detection Sidecar
FastAPI service wrapping fuel_anomaly_model.joblib with internal API key auth,
model SHA-256 integrity verification, and strict input validation.
"""
from __future__ import annotations

import hashlib
import hmac
import logging
import os
from pathlib import Path
from typing import Optional

import joblib
import numpy as np
from fastapi import Depends, FastAPI, Header, HTTPException, status
from pydantic import BaseModel, Field

logging.basicConfig(level=logging.INFO)
logger = logging.getLogger(__name__)

MODEL_PATH = Path(os.getenv("MODEL_PATH", "models/fuel_anomaly_model.joblib"))
DEFAULT_MODEL_SHA256 = "963b203e5af8dbe31c220fea734025d6cfd0205454087a59db7883d403b63530"
EXPECTED_MODEL_SHA256 = (os.getenv("ML_MODEL_SHA256") or DEFAULT_MODEL_SHA256).strip().lower()
MODEL_VERSION = "iforest_v1"
ENABLE_DOCS = os.getenv("ENABLE_DOCS", "false").lower() == "true"

# Load model at startup
_model: Optional[dict] = None


def _verify_model_integrity(path: Path, expected_sha256: str) -> None:
    """Verify SHA-256 checksum before deserializing pickle-based joblib artifacts."""
    if not path.is_file():
        raise FileNotFoundError(f"Model file not found: {path}")

    digest = hashlib.sha256()
    with path.open("rb") as fh:
        for chunk in iter(lambda: fh.read(65536), b""):
            digest.update(chunk)

    actual = digest.hexdigest().lower()
    if not hmac.compare_digest(actual, expected_sha256):
        raise RuntimeError(
            f"Model integrity check failed for {path}: expected SHA-256 {expected_sha256}, got {actual}"
        )


def verify_internal_api_key(
    x_internal_api_key: Optional[str] = Header(default=None, alias="X-Internal-Api-Key"),
) -> None:
    configured_key = os.getenv("INTERNAL_API_KEY", "").strip()
    if not configured_key:
        raise HTTPException(
            status_code=status.HTTP_503_SERVICE_UNAVAILABLE,
            detail="Internal API key is not configured.",
        )

    if not x_internal_api_key:
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Missing or invalid internal API key.",
        )

    expected_hash = hashlib.sha256(configured_key.encode("utf-8")).digest()
    provided_hash = hashlib.sha256(x_internal_api_key.encode("utf-8")).digest()
    if not hmac.compare_digest(expected_hash, provided_hash):
        raise HTTPException(
            status_code=status.HTTP_401_UNAUTHORIZED,
            detail="Missing or invalid internal API key.",
        )


def get_model() -> dict:
    global _model
    if _model is None:
        raise RuntimeError("Model not loaded")
    return _model


app = FastAPI(
    title="Fuel ML Sidecar",
    version="1.0.0",
    docs_url="/docs" if ENABLE_DOCS else None,
    redoc_url="/redoc" if ENABLE_DOCS else None,
    openapi_url="/openapi.json" if ENABLE_DOCS else None,
)


@app.on_event("startup")
async def startup_event() -> None:
    global _model
    logger.info("Verifying model integrity for %s", MODEL_PATH)
    _verify_model_integrity(MODEL_PATH, EXPECTED_MODEL_SHA256)
    logger.info("Loading verified model from %s", MODEL_PATH)
    _model = joblib.load(MODEL_PATH)
    logger.info("Model loaded. Version: %s", _model.get("version", "unknown"))


class PredictRequest(BaseModel):
    vehicle_id: int = Field(..., ge=0, le=10_000_000, description="Integer OBD device vehicle ID")
    avg_speed: float = Field(..., ge=0.0, le=350.0, allow_inf_nan=False)
    idle_ratio: float = Field(..., ge=0.0, le=1.0, allow_inf_nan=False)
    load_factor: float = Field(..., ge=0.0, le=1.5, allow_inf_nan=False)
    ambient_temp: float = Field(..., ge=-60.0, le=80.0, allow_inf_nan=False)
    harsh_events: int = Field(..., ge=0, le=10_000)
    lp100: float = Field(..., ge=0.0, le=500.0, allow_inf_nan=False)
    parked_drop_l: float = Field(..., ge=0.0, le=2_000.0, allow_inf_nan=False)
    fuel_used_l: Optional[float] = Field(default=None, ge=0.0, le=5_000.0, allow_inf_nan=False)
    distance_km: Optional[float] = Field(default=None, ge=0.0, le=50_000.0, allow_inf_nan=False)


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


@app.post(
    "/predict",
    response_model=PredictResponse,
    dependencies=[Depends(verify_internal_api_key)],
)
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
