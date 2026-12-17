import re
from typing import Any

import pytest
from fastapi.testclient import TestClient

from main import create_app

ALICE = {"X-API-Key": "key-alice"}  # u1, vlastní p1 (Apollo)
BOB = {"X-API-Key": "key-bob"}  # u2, vlastní p2 (Gemini)


@pytest.fixture
def client() -> TestClient:
    # čerstvá appka pro každý test = čerstvý stav, testy se navzájem neovlivní
    return TestClient(create_app())


# ── auth: API klíč jako dependency na routeru ──────────────────────────────


def test_health_is_public_and_has_no_envelope(client: TestClient) -> None:
    res = client.get("/health")
    assert res.status_code == 200
    assert res.json() == {"status": "ok"}


@pytest.mark.parametrize("path", ["/me", "/projects", "/projects/p1"])
def test_missing_key_is_401(client: TestClient, path: str) -> None:
    res = client.get(path)
    assert res.status_code == 401
    # HTTPException z dependency má dál defaultní tvar FastAPI
    assert res.json() == {"detail": "invalid or missing API key"}
    assert res.headers["www-authenticate"] == "APIKey"


def test_unknown_key_is_401(client: TestClient) -> None:
    res = client.get("/projects", headers={"X-API-Key": "nope"})
    assert res.status_code == 401
    assert res.json() == {"detail": "invalid or missing API key"}


def test_auth_runs_before_body_validation(client: TestClient) -> None:
    # nepřihlášený s nesmyslným tělem dostane 401, ne 422: dependencies jdou první
    res = client.post("/projects", json={})
    assert res.status_code == 401


# ── current user ───────────────────────────────────────────────────────────


def test_me_returns_the_user_behind_the_key(client: TestClient) -> None:
    res = client.get("/me", headers=BOB)
    assert res.status_code == 200
    assert res.json() == {"data": {"id": "u2", "name": "bob"}}


def test_everyone_sees_only_their_own_projects(client: TestClient) -> None:
    alice = client.get("/projects", headers=ALICE)
    assert alice.status_code == 200
    assert alice.json() == {"data": [{"id": "p1", "name": "Apollo", "owner_id": "u1"}]}
    bob = client.get("/projects", headers=BOB)
    assert bob.json() == {"data": [{"id": "p2", "name": "Gemini", "owner_id": "u2"}]}


def test_create_takes_the_owner_from_the_current_user(client: TestClient) -> None:
    res = client.post("/projects", headers=ALICE, json={"name": "Artemis"})
    assert res.status_code == 201
    assert res.json() == {"data": {"id": "p3", "name": "Artemis", "owner_id": "u1"}}

    mine = client.get("/projects", headers=ALICE).json()["data"]
    assert [p["id"] for p in mine] == ["p1", "p3"]
    theirs = client.get("/projects", headers=BOB).json()["data"]
    assert [p["id"] for p in theirs] == ["p2"]


def test_every_app_has_its_own_state() -> None:
    # service žije v app.state, ne v globální proměnné modulu
    first = TestClient(create_app()).post("/projects", headers=ALICE, json={"name": "A"})
    second = TestClient(create_app()).post("/projects", headers=ALICE, json={"name": "B"})
    assert first.json()["data"]["id"] == "p3"
    assert second.json()["data"]["id"] == "p3", "druhá appka vidí projekt z první → stav je globální"


# ── obálka + výstupní model ────────────────────────────────────────────────


def test_own_project_comes_in_the_envelope(client: TestClient) -> None:
    res = client.get("/projects/p1", headers=ALICE)
    assert res.status_code == 200
    assert res.json() == {"data": {"id": "p1", "name": "Apollo", "owner_id": "u1"}}


def test_deploy_token_never_leaves_the_api(client: TestClient) -> None:
    created = client.post("/projects", headers=ALICE, json={"name": "Artemis"})
    listed = client.get("/projects", headers=ALICE)
    one = client.get("/projects/p1", headers=ALICE)
    for res in (created, listed, one):
        assert res.status_code < 300
        assert "deploy_token" not in res.text
        assert "tok-" not in res.text


def _schema_ref(schema: dict[str, Any], path: str, method: str, status: str) -> str:
    content = schema["paths"][path][method]["responses"][status]["content"]
    ref: str = content["application/json"]["schema"].get("$ref", "")
    return ref


def test_openapi_knows_the_envelope(client: TestClient) -> None:
    # Obálka slepená v middleware vrátí stejný JSON, ale kontrakt o ní neví.
    # response_model=Envelope[...] je filtr i dokumentace.
    schema = client.get("/openapi.json").json()
    for path, method, status in [
        ("/me", "get", "200"),
        ("/projects", "get", "200"),
        ("/projects/{project_id}", "get", "200"),
        ("/projects", "post", "201"),
    ]:
        ref = _schema_ref(schema, path, method, status)
        assert ref.startswith("#/components/schemas/Envelope"), f"{method.upper()} {path} nemá response_model"
    assert "deploy_token" not in str(schema)


# ── doménové chyby → HTTP ──────────────────────────────────────────────────


def test_not_found_error_maps_to_404(client: TestClient) -> None:
    res = client.get("/projects/p99", headers={**ALICE, "X-Request-ID": "req-1"})
    assert res.status_code == 404
    assert res.json() == {
        "error": {"code": "NOT_FOUND", "message": "project p99 not found", "request_id": "req-1"}
    }


def test_access_denied_error_maps_to_403(client: TestClient) -> None:
    res = client.get("/projects/p2", headers={**ALICE, "X-Request-ID": "req-2"})
    assert res.status_code == 403
    assert res.json() == {
        "error": {
            "code": "FORBIDDEN",
            "message": "project p2 belongs to someone else",
            "request_id": "req-2",
        }
    }


def test_errors_are_not_wrapped_in_the_envelope(client: TestClient) -> None:
    # obálka je tvar úspěchu; chyba má svůj tvar a jde přes exception handler
    not_found = client.get("/projects/p99", headers=ALICE)
    assert not_found.status_code == 404
    assert set(not_found.json()) == {"error"}
    unauthorized = client.get("/projects")
    assert unauthorized.status_code == 401
    assert set(unauthorized.json()) == {"detail"}


# ── validace ve stejném tvaru jako doménové chyby ──────────────────────────


@pytest.mark.parametrize("body", [{}, {"name": ""}, {"name": 7}], ids=["missing", "empty", "wrong-type"])
def test_validation_error_has_our_shape(client: TestClient, body: dict[str, object]) -> None:
    res = client.post("/projects", headers={**ALICE, "X-Request-ID": "req-3"}, json=body)
    assert res.status_code == 422
    payload = res.json()
    assert "detail" not in payload, "pořád defaultní tvar FastAPI — chybí handler na RequestValidationError"
    assert set(payload) == {"error"}
    assert set(payload["error"]) == {"code", "message", "request_id"}
    assert payload["error"]["code"] == "VALIDATION"
    assert "name" in payload["error"]["message"], "zpráva má říct, které pole je špatně"
    assert payload["error"]["request_id"] == "req-3"


def test_invalid_project_is_not_created(client: TestClient) -> None:
    client.post("/projects", headers=ALICE, json={"name": ""})
    assert len(client.get("/projects", headers=ALICE).json()["data"]) == 1


# ── request id ─────────────────────────────────────────────────────────────


def test_incoming_request_id_is_echoed(client: TestClient) -> None:
    res = client.get("/health", headers={"X-Request-ID": "abc-123"})
    assert res.headers["x-request-id"] == "abc-123"


def test_request_id_is_generated_per_request(client: TestClient) -> None:
    first = client.get("/health").headers["x-request-id"]
    second = client.get("/health").headers["x-request-id"]
    assert re.fullmatch(r"[0-9a-f-]{32,36}", first)
    assert first != second


def test_error_body_and_header_carry_the_same_generated_id(client: TestClient) -> None:
    res = client.get("/projects/p99", headers=ALICE)
    assert res.status_code == 404
    assert res.json()["error"]["request_id"] == res.headers["x-request-id"]


def test_responses_that_never_reach_a_handler_have_the_header_too(client: TestClient) -> None:
    # 401 vznikne v dependency, 404 v routeru — middleware obaluje obojí
    assert client.get("/projects", headers={"X-Request-ID": "r-401"}).headers["x-request-id"] == "r-401"
    unknown = client.get("/nope", headers={"X-Request-ID": "r-404"})
    assert unknown.status_code == 404
    assert unknown.headers["x-request-id"] == "r-404"
