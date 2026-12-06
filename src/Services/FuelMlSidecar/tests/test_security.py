"""
Security regression tests for FuelMlSidecar:
- Internal API key authentication enforcement on /predict
- Model SHA-256 integrity verification before joblib deserialization
- Pydantic input bounds validation
"""
import os
import sys
from pathlib import Path
import pytest

sys.path.insert(0, os.path.dirname(os.path.dirname(__file__)))

from fastapi import HTTPException
from pydantic import ValidationError
import main


def test_verify_internal_api_key_rejects_missing_or_wrong_key(monkeypatch):
    monkeypatch.setenv("INTERNAL_API_KEY", "super-secret-internal-key-123456")

    with pytest.raises(HTTPException) as missing:
        main.verify_internal_api_key(None)
    assert missing.value.status_code == 401

    with pytest.raises(HTTPException) as wrong:
        main.verify_internal_api_key("wrong-key")
    assert wrong.value.status_code == 401

    # Valid key passes without raising
    main.verify_internal_api_key("super-secret-internal-key-123456")


def test_verify_internal_api_key_fails_closed_when_unconfigured(monkeypatch):
    monkeypatch.delenv("INTERNAL_API_KEY", raising=False)

    with pytest.raises(HTTPException) as exc:
        main.verify_internal_api_key("any-key")
    assert exc.value.status_code == 503


def test_model_integrity_check_rejects_mismatched_hash(tmp_path: Path):
    fake_model = tmp_path / "model.joblib"
    fake_model.write_bytes(b"tampered-artifact")

    with pytest.raises(RuntimeError, match="integrity check failed"):
        main._verify_model_integrity(fake_model, "0" * 64)


def test_predict_request_rejects_out_of_bounds_values():
    with pytest.raises(ValidationError):
        main.PredictRequest(
            vehicle_id=-1,
            avg_speed=50.0,
            idle_ratio=0.1,
            load_factor=0.5,
            ambient_temp=20.0,
            harsh_events=0,
            lp100=10.0,
            parked_drop_l=0.0,
        )

    with pytest.raises(ValidationError):
        main.PredictRequest(
            vehicle_id=1,
            avg_speed=float("nan"),
            idle_ratio=0.1,
            load_factor=0.5,
            ambient_temp=20.0,
            harsh_events=0,
            lp100=10.0,
            parked_drop_l=0.0,
        )
