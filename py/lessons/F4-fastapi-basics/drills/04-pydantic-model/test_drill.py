"""Drill 04 — Pydantic modely pro vstup a výstup. Appka nemá stav, stačí modulové `app`."""

from typing import Any

import pytest
from fastapi.testclient import TestClient
from pydantic import ValidationError

from drill import UserCreate, UserOut, app

client = TestClient(app)

VALID: dict[str, Any] = {"email": "alice@example.com", "name": "Alice", "password": "correct-horse"}


def test_valid_user_is_created_with_201() -> None:
    res = client.post("/users", json={**VALID, "age": 40})
    assert res.status_code == 201, "FastAPI dává POSTu default 200; 201 si musíš říct"
    assert res.json() == {"id": 1, "email": "alice@example.com", "name": "Alice", "age": 40}


def test_age_is_optional() -> None:
    res = client.post("/users", json=VALID)
    assert res.status_code == 201
    assert res.json() == {"id": 1, "email": "alice@example.com", "name": "Alice", "age": None}


def test_password_never_leaves_the_server() -> None:
    body = client.post("/users", json=VALID).json()
    assert "password" not in body, "výstup musí jít přes UserOut (response_model / návratový typ)"
    assert "password" not in UserOut.model_fields


def test_strings_are_stripped_before_validation() -> None:
    res = client.post("/users", json={**VALID, "name": "  Alice  ", "email": " alice@example.com "})
    assert res.status_code == 201
    assert res.json()["name"] == "Alice"
    assert res.json()["email"] == "alice@example.com"
    # po ořezu zbude jeden znak → min_length=2 neprojde
    assert client.post("/users", json={**VALID, "name": " A "}).status_code == 422


@pytest.mark.parametrize(
    ("label", "body"),
    [
        ("email bez @", {**VALID, "email": "nope"}),
        ("email bez domény", {**VALID, "email": "alice@example"}),
        ("email s mezerou uvnitř", {**VALID, "email": "al ice@example.com"}),
        ("krátké jméno", {**VALID, "name": "A"}),
        ("dlouhé jméno", {**VALID, "name": "x" * 51}),
        ("krátké heslo", {**VALID, "password": "1234567"}),
        ("záporný věk", {**VALID, "age": -1}),
        ("věk není celé číslo", {**VALID, "age": 1.5}),
        ("chybí email", {"name": "Alice", "password": "correct-horse"}),
    ],
)
def test_invalid_body_is_422(label: str, body: dict[str, Any]) -> None:
    assert client.post("/users", json=body).status_code == 422, label


def test_unknown_field_is_rejected() -> None:
    res = client.post("/users", json={**VALID, "role": "admin"})
    assert res.status_code == 422, 'bez extra="forbid" Pydantic neznámá pole tiše zahodí'
    assert res.json()["detail"][0]["type"] == "extra_forbidden"
    assert res.json()["detail"][0]["loc"] == ["body", "role"]


def test_model_validates_without_http() -> None:
    user = UserCreate.model_validate({**VALID, "name": "  Alice "})
    assert user.name == "Alice"
    with pytest.raises(ValidationError):
        UserCreate.model_validate({**VALID, "password": "short"})
